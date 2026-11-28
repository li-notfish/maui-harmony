#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Runtime.InteropServices;
using HarmonyOS.Bindings.NativeNode;
using HarmonyOS.Interop;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Devices;
using MCollectionView = Microsoft.Maui.Controls.CollectionView;
using ArkList = HarmonyOS.ArkUI.List;
using ArkListItem = HarmonyOS.ArkUI.ListItem;
using ArkListItemGroup = HarmonyOS.ArkUI.ListItemGroup;
using ArkUIGestureEvent = HarmonyOS.ArkUI.ArkUIGestureEvent;
using ArkUINode = HarmonyOS.Bindings.NativeNode.ArkUINodeBase;

namespace Microsoft.Maui.Controls.Handlers.Items;

/// <summary>Hosts CollectionView with ArkUI List/ListItemGroup virtualization.</summary>
public partial class CollectionViewHandler : ReorderableItemsViewHandler<ReorderableItemsView>
{
	private ArkUINodeAdapter? _adapter;
	private List<CollectionViewGroup> _groups = new();
	private readonly Dictionary<nint, GroupState> _groupStates = new();
	private INotifyCollectionChanged? _observed;
	private readonly List<INotifyCollectionChanged> _observedGroups = new();
	private bool _applyingSelection;
	private bool _suppressCollectionChange;
	private bool _canReorderItems;
	private ReorderGestureState? _activeReorder;
	private ItemsUpdatingScrollMode _itemsUpdatingScrollMode;
	private bool _hasVisibleRange;
	private int _firstVisibleGroup;
	private int _firstVisibleItem;
	private int _scrollRequestVersion;
	private float? _firstItemMainSize;
	private ArkUINode? _measureFirstNode;

	protected override ArkList CreatePlatformView()
	{
		var list = new ArkList();
		list.SetWidthPercent(1.0f);
		return list;
	}

	protected override void ConnectHandler(ArkUINodeBase platformView)
	{
		base.ConnectHandler(platformView);
		var list = (ArkList)platformView;
		list.ScrollVisibleContentChange += OnScrollVisibleContentChange;
		UpdateItemsUpdatingScrollMode();
		UpdateCanReorderItems();
		_adapter = new ArkUINodeAdapter();
		_adapter.SetEventReceiver(OnAdapterEvent);
		list.SetNodeAdapter(_adapter.Handle);
		Reload();
	}

	protected override void DisconnectHandler(ArkUINodeBase platformView)
	{
		_scrollRequestVersion++;
		_measureFirstNode?.SetAreaChangeObserver(null);
		_measureFirstNode = null;
		var list = (ArkList)platformView;
		list.ScrollVisibleContentChange -= OnScrollVisibleContentChange;
		UnhookItemsSource();
		if (_adapter is not null)
		{
			// Let the list detach live groups while their managed state and native
			// nodes are still valid; ON_REMOVE callbacks use _groupStates here.
			((ArkList)platformView).ResetNodeAdapter();
			_adapter.Dispose();
			_adapter = null;
		}
		foreach (var state in _groupStates.Values.ToArray())
			DisposeGroupState(state);
		_groupStates.Clear();
		base.DisconnectHandler(platformView);
	}

	public static void MapItems(CollectionViewHandler handler, MCollectionView view)
	{
		handler.UnhookItemsSource();
		if (view.ItemsSource is INotifyCollectionChanged incc)
		{
			handler._observed = incc;
			incc.CollectionChanged += handler.OnItemsCollectionChanged;
		}
		handler._hasVisibleRange = false;
		handler.Reload();
	}

	public static void MapStructure(CollectionViewHandler handler, MCollectionView view)
		=> handler.Reload();

	public static void MapSelection(CollectionViewHandler handler, MCollectionView view)
		=> handler.UpdateSelectionFromVirtualView();

	public static void MapItemsLayout(CollectionViewHandler handler, MCollectionView view)
	{
		var list = (ArkList)handler.PlatformView;
		int lanes = 1;
		float gutter = 0f, space = 0f;
		bool horizontal = view.ItemsLayout is ItemsLayout { Orientation: ItemsLayoutOrientation.Horizontal };
		if (view.ItemsLayout is GridItemsLayout g)
		{
			lanes = Math.Max(1, g.Span);
			if (horizontal)
			{
				gutter = (float)g.VerticalItemSpacing;
				space = (float)g.HorizontalItemSpacing;
			}
			else
			{
				gutter = (float)g.HorizontalItemSpacing;
				space = (float)g.VerticalItemSpacing;
			}
		}
		else if (view.ItemsLayout is LinearItemsLayout l)
		{
			space = (float)l.ItemSpacing;
		}
		list.SetDirection(horizontal ? ArkUI_Axis.ARKUI_AXIS_HORIZONTAL : ArkUI_Axis.ARKUI_AXIS_VERTICAL);
		list.SetLanes((uint)lanes, gutter);
		list.SetSpace(space);
		ItemsViewHandler<ReorderableItemsView>.UpdateScrollBarVisibility(handler, view);
		handler.UpdateItemSizingStrategy();
	}

	private void UnhookItemsSource()
	{
		if (_observed is not null)
		{
			_observed.CollectionChanged -= OnItemsCollectionChanged;
			_observed = null;
		}
		UnhookGroups();
	}

	private void HookGroups()
	{
		UnhookGroups();
		foreach (var group in _groups)
		{
			if (group.Group is not INotifyCollectionChanged observableGroup ||
				_observedGroups.Contains(observableGroup))
				continue;
			observableGroup.CollectionChanged += OnItemsCollectionChanged;
			_observedGroups.Add(observableGroup);
		}
	}

	private void UnhookGroups()
	{
		foreach (var group in _observedGroups)
			group.CollectionChanged -= OnItemsCollectionChanged;
		_observedGroups.Clear();
	}

	private void OnItemsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (!_suppressCollectionChange)
			Reload();
	}

	internal void UpdateItemsUpdatingScrollMode()
		=> _itemsUpdatingScrollMode = VirtualView.ItemsUpdatingScrollMode;

	internal void UpdateCanReorderItems()
	{
		_canReorderItems = VirtualView.CanReorderItems;
		if (!_canReorderItems && _activeReorder is { } active)
			FinishReorder(active);

		foreach (var state in _groupStates.Values)
		foreach (var entry in state.Items.Values)
			UpdateReorderGesture(state, entry.Node);
	}

	internal override void UpdateItems()
	{
		if (PlatformView is ArkList)
			MapItemsLayout(this, (MCollectionView)VirtualView);
		Reload();
	}

	private void Reload()
	{
		if (_adapter is null)
			return;
		if (_activeReorder is { } active)
			FinishReorder(active);

		var hadVisibleRange = _hasVisibleRange;
		var oldGroup = _firstVisibleGroup;
		var oldItem = _firstVisibleItem;
		var oldSlot = TryGetSlot(oldGroup, oldItem);
		var oldContext = oldSlot?.Context;
		var hadOldContext = oldSlot.HasValue;

		_groups = BuildGroups((MCollectionView)VirtualView);
		HookGroups();
		UpdateCanReorderItems();
		_adapter.SetTotalCount(_groups.Count);
		_adapter.ReloadAllItems();
		UpdateSelectionFromVirtualView();

		var version = ++_scrollRequestVersion;
		VirtualView.Dispatcher.Dispatch(() =>
			ApplyScrollModeAfterReload(version, hadVisibleRange, oldGroup, oldItem, hadOldContext, oldContext));
	}

	void ApplyScrollModeAfterReload(int version, bool hadVisibleRange, int oldGroup, int oldItem,
		bool hadOldContext, object? oldContext)
	{
		if (_adapter is null || version != _scrollRequestVersion || PlatformView is not ArkList list)
			return;

		if (_itemsUpdatingScrollMode == ItemsUpdatingScrollMode.KeepLastItemInView)
		{
			for (var group = _groups.Count - 1; group >= 0; group--)
			{
				var itemCount = ItemSlotCount(_groups[group]);
				if (itemCount > 0)
				{
					list.ScrollToIndexInGroup(group, itemCount - 1);
					break;
				}
			}
			return;
		}

		if (!hadVisibleRange)
			return;

		var targetGroup = oldGroup;
		var targetItem = oldItem;
		if (_itemsUpdatingScrollMode == ItemsUpdatingScrollMode.KeepItemsInView && hadOldContext)
		{
			var found = false;
			for (var group = 0; group < _groups.Count && !found; group++)
			{
				var slots = _groups[group].ItemSlots;
				for (var item = 0; item < slots.Count; item++)
				{
					if (!Equals(slots[item].Context, oldContext))
						continue;
					targetGroup = group;
					targetItem = item;
					found = true;
					break;
				}
			}
		}

		if (targetGroup >= 0 && targetGroup < _groups.Count)
		{
			var count = ItemSlotCount(_groups[targetGroup]);
			if (count > 0)
				list.ScrollToIndexInGroup(targetGroup, Math.Clamp(targetItem, 0, count - 1));
		}
	}

	void OnScrollVisibleContentChange(ArkUINodeEvent e)
	{
		_firstVisibleGroup = e.ComponentData(0).i32;
		_firstVisibleItem = e.ComponentData(1).i32;
		_hasVisibleRange = _firstVisibleGroup >= 0 && _firstVisibleItem >= 0;
	}

	CollectionViewSlot? TryGetSlot(int group, int item)
	{
		if (group < 0 || group >= _groups.Count)
			return null;
		var slots = _groups[group].ItemSlots;
		return item >= 0 && item < slots.Count ? slots[item] : null;
	}

	static int ItemSlotCount(CollectionViewGroup group) => group.ItemSlots.Count;

	internal void UpdateSelectionFromVirtualView()
	{
		if (_applyingSelection || VirtualView is not SelectableItemsView selectable)
			return;

		_applyingSelection = true;
		try
		{
			foreach (var state in _groupStates.Values)
			foreach (var entry in state.Items.Values)
			{
				if (entry.Node is ArkListItem item)
					item.SetSelectionVisual(IsSelected(selectable, item.ItemContext));
			}
		}
		finally
		{
			_applyingSelection = false;
		}
	}

	static bool IsSelected(SelectableItemsView selectable, object? item)
	{
		if (item is null)
			return false;
		return selectable.SelectionMode switch
		{
			SelectionMode.Single => Equals(selectable.SelectedItem, item),
			SelectionMode.Multiple => selectable.SelectedItems?.Any(selected => Equals(selected, item)) == true,
			_ => false,
		};
	}

	internal static List<CollectionViewGroup> BuildGroups(MCollectionView view)
	{
		var groups = new List<CollectionViewGroup>();
		if (view is GroupableItemsView { IsGrouped: true } grouped)
		{
			if (view.ItemsSource is not null)
			{
				foreach (var group in view.ItemsSource)
				{
					var slots = new List<CollectionViewSlot>();
					if (grouped.GroupHeaderTemplate is not null)
						slots.Add(new(CollectionViewSlotKind.Header, group, grouped.GroupHeaderTemplate));
					if (group is IEnumerable members)
					{
						foreach (var member in members)
							slots.Add(new(CollectionViewSlotKind.Item, member, null));
					}
					if (grouped.GroupFooterTemplate is not null)
						slots.Add(new(CollectionViewSlotKind.Footer, group, grouped.GroupFooterTemplate));
					groups.Add(new(group, slots));
				}
			}

			if (groups.Count == 0 && (view.EmptyView is not null || view.EmptyViewTemplate is not null))
			{
				groups.Add(new(null, new List<CollectionViewSlot>
				{
					new(CollectionViewSlotKind.Empty, view.EmptyView, view.EmptyViewTemplate)
				}));
			}
			return groups;
		}

		var plainSlots = new List<CollectionViewSlot>();
		if (view.Header is not null || view.HeaderTemplate is not null)
			plainSlots.Add(new(CollectionViewSlotKind.Header, view.Header, view.HeaderTemplate));

		var hasItems = false;
		if (view.ItemsSource is not null)
		{
			foreach (var item in view.ItemsSource)
			{
				hasItems = true;
				plainSlots.Add(new(CollectionViewSlotKind.Item, item, null));
			}
		}

		if (!hasItems && (view.EmptyView is not null || view.EmptyViewTemplate is not null))
			plainSlots.Add(new(CollectionViewSlotKind.Empty, view.EmptyView, view.EmptyViewTemplate));

		if (view.Footer is not null || view.FooterTemplate is not null)
			plainSlots.Add(new(CollectionViewSlotKind.Footer, view.Footer, view.FooterTemplate));

		if (plainSlots.Count == 0)
			return groups;

		groups.Add(new(null, plainSlots));
		return groups;
	}

	private void OnAdapterEvent(ArkUI_NodeAdapterEventView ev)
	{
		switch (ev.Type)
		{
			case ArkUI_NodeAdapterEventType.NODE_ADAPTER_EVENT_ON_GET_NODE_ID:
				ev.SetNodeId(ev.ItemIndex);
				break;
			case ArkUI_NodeAdapterEventType.NODE_ADAPTER_EVENT_ON_ADD_NODE_TO_ADAPTER:
				var group = MaterializeGroup(ev.ItemIndex);
				if (group is not null)
					ev.SetItem(group.NativeHandle);
				break;
			case ArkUI_NodeAdapterEventType.NODE_ADAPTER_EVENT_ON_REMOVE_NODE_FROM_ADAPTER:
				DematerializeGroup(ev.RemovedNode);
				break;
		}
	}

	private ArkListItemGroup? MaterializeGroup(int index)
	{
		if (index < 0 || index >= _groups.Count)
			return null;

		var data = _groups[index];
		var state = new GroupState(data);

		if (data.Slots.Where(s => s.Kind == CollectionViewSlotKind.Header)
			.Cast<CollectionViewSlot?>().FirstOrDefault() is { } headerSlot)
		{
			var (node, view) = CreateNode(headerSlot, selectable: false);
			state.HeaderNode = node;
			state.HeaderView = view;
			state.Node.SetHeader(node);
		}
		if (data.Slots.Where(s => s.Kind == CollectionViewSlotKind.Footer)
			.Cast<CollectionViewSlot?>().FirstOrDefault() is { } footerSlot)
		{
			var (node, view) = CreateNode(footerSlot, selectable: false);
			state.FooterNode = node;
			state.FooterView = view;
			state.Node.SetFooter(node);
		}

		state.ItemSlots.AddRange(data.Slots.Where(s =>
			s.Kind == CollectionViewSlotKind.Item || s.Kind == CollectionViewSlotKind.Empty));
		state.Adapter.SetEventReceiver(e => OnGroupAdapterEvent(state, e));
		state.Adapter.SetTotalCount(state.ItemSlots.Count);
		state.Node.SetNodeAdapter(state.Adapter.Handle);

		_groupStates[state.Node.NativeHandle] = state;
		return state.Node;
	}

	private void OnGroupAdapterEvent(GroupState state, ArkUI_NodeAdapterEventView ev)
	{
		switch (ev.Type)
		{
			case ArkUI_NodeAdapterEventType.NODE_ADAPTER_EVENT_ON_GET_NODE_ID:
				ev.SetNodeId(ev.ItemIndex);
				break;
			case ArkUI_NodeAdapterEventType.NODE_ADAPTER_EVENT_ON_ADD_NODE_TO_ADAPTER:
				var node = MaterializeItem(state, ev.ItemIndex);
				if (node is not null)
					ev.SetItem(node.NativeHandle);
				break;
			case ArkUI_NodeAdapterEventType.NODE_ADAPTER_EVENT_ON_REMOVE_NODE_FROM_ADAPTER:
				DematerializeItem(state, ev.RemovedNode);
				break;
		}
	}

	private ArkUINode? MaterializeItem(GroupState state, int index)
	{
		if (index < 0 || index >= state.ItemSlots.Count)
			return null;
		var slot = state.ItemSlots[index];
		var (node, view) = CreateNode(slot, selectable: slot.Kind == CollectionViewSlotKind.Item);
		state.Items[node.NativeHandle] = (node, view);
		UpdateReorderGesture(state, node);
		ApplyItemSizing(node);
		return node;
	}

	private (ArkUINode Node, View View) CreateNode(CollectionViewSlot slot, bool selectable)
	{
		View view;
		if (slot.Kind is not CollectionViewSlotKind.Item && slot.Context is View directView)
		{
			view = directView;
		}
		else
		{
			view = (slot.Kind == CollectionViewSlotKind.Item
				? slot.Template ?? VirtualView?.ItemTemplate
				: slot.Template)?.CreateContent() as View
				?? new Label { Text = slot.Context?.ToString() ?? string.Empty };
			view.BindingContext = slot.Context;
		}

		var handler = ((IView)view).ToHandler(MauiContext!);
		if (handler.PlatformView is not ArkUINode node)
			throw new InvalidOperationException($"CollectionView slot handler did not create an ArkUI node: {view.GetType().Name}");

		if (slot.Kind is CollectionViewSlotKind.Header or CollectionViewSlotKind.Footer)
		{
			node.SetWidthPercent(1.0f);
			return (node, view);
		}

		if (IsHorizontalLayout)
			node.SetWidthAuto();
		else
			node.SetWidthPercent(1.0f);
		var item = new ArkListItem { ItemContext = slot.Context, IsReorderCandidate = selectable };
		if (!IsHorizontalLayout)
			item.SetWidthPercent(1.0f);
		item.SetContent(node);
		if (selectable)
		{
			item.Clicked += _ => ApplySelection(slot.Context);
			item.SelectionChanged += e => ApplySelection(slot.Context, e.ComponentData(0).i32 != 0);
			if (VirtualView is SelectableItemsView selectableView)
				item.SetSelectionVisual(IsSelected(selectableView, slot.Context));
		}
		return (item, view);
	}

	private void HandleItemClick(object? item)
		=> ApplySelection(item);

	void ApplySelection(object? item, bool? nativeSelected = null)
	{
		if (_applyingSelection || item is null || VirtualView is not SelectableItemsView selectable ||
			selectable.SelectionMode == SelectionMode.None)
			return;
		if (nativeSelected == false && selectable.SelectionMode == SelectionMode.Single &&
			!Equals(selectable.SelectedItem, item))
			return;

		_applyingSelection = true;
		try
		{
			if (selectable.SelectionMode == SelectionMode.Single)
			{
				var select = nativeSelected != false;
				selectable.SelectedItem = select ? item : null;
				selectable.UpdateSelectedItems(select ? new List<object> { item } : new List<object>());
			}
			else
			{
				var current = selectable.SelectedItems?.ToList() ?? new List<object>();
				var contains = current.Any(selected => Equals(selected, item));
				var select = nativeSelected ?? !contains;
				if (select && !contains)
					current.Add(item);
				else if (!select)
					current.RemoveAll(selected => Equals(selected, item));
				selectable.SelectedItems = current;
			}
		}
		finally
		{
			_applyingSelection = false;
		}

		UpdateSelectionFromVirtualView();
	}

	internal static void ApplySelection(SelectableItemsView? selectable, object? item)
	{
		if (selectable is null || selectable.SelectionMode == SelectionMode.None)
			return;

		if (selectable.SelectionMode == SelectionMode.Single)
		{
			selectable.SelectedItem = item;
			selectable.UpdateSelectedItems(new List<object> { item! });
			return;
		}

		var current = selectable.SelectedItems?.ToList() ?? new List<object>();
		if (!current.Remove(item!))
			current.Add(item!);
		selectable.SelectedItems = current;
	}

	void UpdateReorderGesture(GroupState state, ArkUINode node)
	{
		if (node is not ArkListItem item)
			return;
		var handle = node.NativeHandle;
		if (!_canReorderItems || !item.IsReorderCandidate)
		{
			DisposeReorderGesture(state, handle);
			return;
		}
		if (state.ReorderGestures.ContainsKey(handle))
			return;

		var gesture = new ReorderGestureState(state, item);
		gesture.LongPress.GestureEvent = e => OnReorderLongPress(gesture, e);
		gesture.Pan.GestureEvent = e => OnReorderPan(gesture, e);
		// Parallel keeps ordinary List scrolling intact until the long press has accepted.
		try
		{
			gesture.LongPress.Attach(item, HarmonyOS.ArkUI.ArkGesturePriority.Parallel);
			gesture.Pan.Attach(item, HarmonyOS.ArkUI.ArkGesturePriority.Parallel);
		}
		catch (Exception ex)
		{
			gesture.Dispose();
			HiLog.Error("HarmonyHost", $"[CollectionView] Failed to attach reorder gestures: {ex}");
			return;
		}
		state.ReorderGestures[handle] = gesture;
	}

	void DisposeReorderGesture(GroupState state, nint handle)
	{
		if (!state.ReorderGestures.Remove(handle, out var gesture))
			return;
		if (ReferenceEquals(_activeReorder, gesture))
		{
			_activeReorder = null;
			SetListScrollInteraction(true);
			gesture.Item.SetTranslate(0, 0);
			gesture.Item.SetZIndex(0);
		}
		gesture.Dispose();
	}

	void OnReorderLongPress(ReorderGestureState gesture, ArkUIGestureEvent e)
	{
		if (e.Action.HasFlag(HarmonyOS.ArkUI.ArkGestureAction.Accept))
		{
			if (!_canReorderItems || _activeReorder is not null)
				return;
			var index = FindNativeIndex(gesture);
			if (index < 0)
				return;
			gesture.CurrentNativeIndex = index;
			gesture.Moved = false;
			_activeReorder = gesture;
			SetListScrollInteraction(false);
			gesture.Item.SetZIndex(1000);
		}
		else if (e.Action.HasFlag(HarmonyOS.ArkUI.ArkGestureAction.End | HarmonyOS.ArkUI.ArkGestureAction.Cancel))
		{
			FinishReorder(gesture);
		}
	}

	void OnReorderPan(ReorderGestureState gesture, ArkUIGestureEvent e)
	{
		if (!ReferenceEquals(_activeReorder, gesture))
			return;
		if (e.Action.HasFlag(HarmonyOS.ArkUI.ArkGestureAction.End | HarmonyOS.ArkUI.ArkGestureAction.Cancel))
		{
			FinishReorder(gesture);
			return;
		}
		if (!e.Action.HasFlag(HarmonyOS.ArkUI.ArkGestureAction.Update))
			return;

		try
		{
			var offsetX = e.PanOffsetX;
			var offsetY = e.PanOffsetY;
			var itemPosition = GetNodeWindowPosition(gesture.Item);
			var listPosition = PlatformView is ArkUINode listNode ? GetNodeWindowPosition(listNode) : null;
			var itemSize = gesture.Item.MeasuredSize;
			if (itemPosition.HasValue && listPosition.HasValue && PlatformView is ArkUINode list)
			{
				var listSize = list.MeasuredSize;
				var minX = listPosition.Value.x - itemPosition.Value.x;
				var minY = listPosition.Value.y - itemPosition.Value.y;
				var maxX = minX + listSize.width - itemSize.width;
				var maxY = minY + listSize.height - itemSize.height;
				offsetX = maxX < minX ? 0 : Math.Clamp(offsetX, minX, maxX);
				offsetY = maxY < minY ? 0 : Math.Clamp(offsetY, minY, maxY);
			}
			if (IsHorizontalLayout)
				offsetY = 0;
			else if (VirtualView.ItemsLayout is not GridItemsLayout)
				offsetX = 0;

			var density = DeviceDisplay.Current.MainDisplayInfo.Density;
			if (density <= 0 || double.IsNaN(density) || double.IsInfinity(density))
				density = 1d;
			gesture.Item.SetTranslate((float)(offsetX / density), (float)(offsetY / density));

			if (!itemPosition.HasValue || itemSize.width <= 0 || itemSize.height <= 0)
				return;
			var centerX = itemPosition.Value.x + itemSize.width / 2f + offsetX;
			var centerY = itemPosition.Value.y + itemSize.height / 2f + offsetY;
			var targetIndex = HitTestReorderTarget(centerX, centerY, gesture);
			if (targetIndex < 0 || targetIndex == gesture.CurrentNativeIndex)
				return;
			var previousIndex = gesture.CurrentNativeIndex;
			var previouslyMoved = gesture.Moved;
			gesture.CurrentNativeIndex = targetIndex;
			gesture.Moved = true;
			if (!TryMoveItem(previousIndex, targetIndex))
			{
				gesture.CurrentNativeIndex = previousIndex;
				gesture.Moved = previouslyMoved;
				return;
			}
			// SendReorderCompleted can run user code that replaces ItemsSource or disconnects us.
			if (!ReferenceEquals(_activeReorder, gesture))
				return;
		}
		catch (Exception ex)
		{
			HiLog.Error("HarmonyHost", $"[CollectionView] Reorder gesture failed: {ex}");
			FinishReorder(gesture);
		}
	}

	void FinishReorder(ReorderGestureState gesture)
	{
		if (!ReferenceEquals(_activeReorder, gesture))
			return;
		_activeReorder = null;
		SetListScrollInteraction(true);
		gesture.Item.SetTranslate(0, 0);
		gesture.Item.SetZIndex(0);
		if (!gesture.Moved)
			return;
		gesture.Moved = false;

		// Never dispose recognizers synchronously from their native callback frame.
		var version = ++_scrollRequestVersion;
		VirtualView.Dispatcher.Dispatch(() =>
		{
			if (_adapter is not null && version == _scrollRequestVersion)
				Reload();
		});
	}

	void SetListScrollInteraction(bool enabled)
	{
		if (PlatformView is ArkList list)
			list.EnableScrollInteraction = enabled;
	}

	int HitTestReorderTarget(float x, float y, ReorderGestureState source)
	{
		foreach (var state in _groupStates.Values)
		foreach (var entry in state.Items.Values)
		{
			if (entry.Node is not ArkListItem { IsReorderCandidate: true } target || ReferenceEquals(target, source.Item))
				continue;
			var position = GetNodeWindowPosition(target);
			if (!position.HasValue)
				continue;
			var size = target.MeasuredSize;
			if (x < position.Value.x || y < position.Value.y ||
				x >= position.Value.x + size.width || y >= position.Value.y + size.height)
				continue;
			return FindNativeIndex(state, target);
		}
		return -1;
	}

	int FindNativeIndex(ReorderGestureState gesture) => FindNativeIndex(gesture.Owner, gesture.Item);

	int FindNativeIndex(GroupState state, ArkListItem item)
	{
		var nativeIndex = 0;
		foreach (var group in _groups)
		{
			var sameGroup = Equals(group.Group, state.Data.Group);
			foreach (var slot in group.ItemSlots)
			{
				if (sameGroup && slot.Kind == CollectionViewSlotKind.Item && Equals(slot.Context, item.ItemContext))
					return nativeIndex;
				nativeIndex++;
			}
		}
		return -1;
	}

	static ArkUI_IntOffset? GetNodeWindowPosition(ArkUINode node)
	{
		var status = OH_ArkUI_NodeUtils_GetLayoutPositionInWindow(node.NativeHandle, out var position);
		return status == 0 ? position : null;
	}

	[DllImport("libace_ndk.z.so", EntryPoint = "OH_ArkUI_NodeUtils_GetLayoutPositionInWindow")]
	static extern int OH_ArkUI_NodeUtils_GetLayoutPositionInWindow(IntPtr node, out ArkUI_IntOffset globalOffset);

	sealed class ReorderGestureState : IDisposable
	{
		public ReorderGestureState(GroupState owner, ArkListItem item)
		{
			Owner = owner;
			Item = item;
			LongPress = new HarmonyOS.ArkUI.ArkLongPressGesture(fingers: 1, repeat: false, durationMs: 500);
			Pan = new HarmonyOS.ArkUI.ArkPanGesture(fingers: 1, directions: HarmonyOS.ArkUI.ArkGestureDirection.All);
		}

		public GroupState Owner { get; }
		public ArkListItem Item { get; }
		public HarmonyOS.ArkUI.ArkLongPressGesture LongPress { get; }
		public HarmonyOS.ArkUI.ArkPanGesture Pan { get; }
		public int CurrentNativeIndex { get; set; }
		public bool Moved { get; set; }
		public void Dispose()
		{
			LongPress.Dispose();
			Pan.Dispose();
		}
	}

	bool TryMoveItem(int fromIndex, int toIndex)
	{
		if (!_canReorderItems || _adapter is null)
			return false;
		if (fromIndex == toIndex)
			return true;
		if (!TryGetReorderPosition(fromIndex, out var from) || !TryGetReorderPosition(toIndex, out var to) ||
			from.Group >= _groups.Count || to.Group >= _groups.Count)
			return false;
		if (from.Group != to.Group && !VirtualView.CanMixGroups)
			return false;

		var fromList = GetItemsList(from.Group);
		var toList = GetItemsList(to.Group);
		if (fromList is null || toList is null || fromList.IsReadOnly || fromList.IsFixedSize ||
			toList.IsReadOnly || toList.IsFixedSize || from.Item < 0 || from.Item >= fromList.Count ||
			to.Item < 0 || to.Item > toList.Count)
			return false;

		var movedItem = fromList[from.Item];
		_suppressCollectionChange = true;
		try
		{
			fromList.RemoveAt(from.Item);
			try
			{
				var insertIndex = from.Group != to.Group && from.Group < to.Group ? to.Item + 1 : to.Item;
				toList.Insert(insertIndex, movedItem);
			}
			catch
			{
				fromList.Insert(from.Item, movedItem);
				throw;
			}
		}
		catch (Exception ex)
		{
			HiLog.Error("HarmonyHost", $"[CollectionView] ItemsSource rejected reorder: {ex}");
			return false;
		}
		finally
		{
			_suppressCollectionChange = false;
		}

		_groups = BuildGroups((MCollectionView)VirtualView);
		UpdateGroupSnapshots();
		VirtualView.SendReorderCompleted();
		return true;
	}

	IList? GetItemsList(int group)
		=> VirtualView.IsGrouped ? _groups[group].Group as IList : VirtualView.ItemsSource as IList;

	bool TryGetReorderPosition(int nativeIndex, out ReorderPosition position)
	{
		position = default;
		if (nativeIndex < 0)
			return false;

		for (var group = 0; group < _groups.Count; group++)
		{
			var slots = _groups[group].ItemSlots;
			if (nativeIndex >= slots.Count)
			{
				nativeIndex -= slots.Count;
				continue;
			}
			if (slots[nativeIndex].Kind != CollectionViewSlotKind.Item)
				return false;

			var itemIndex = 0;
			for (var slot = 0; slot < nativeIndex; slot++)
			{
				if (slots[slot].Kind == CollectionViewSlotKind.Item)
					itemIndex++;
			}
			position = new(group, itemIndex);
			return true;
		}
		return false;
	}

	void UpdateGroupSnapshots()
	{
		foreach (var state in _groupStates.Values)
		{
			var snapshot = _groups.FirstOrDefault(group => Equals(group.Group, state.Data.Group));
			if (snapshot is null)
				continue;
			state.Data = snapshot;
			state.ItemSlots.Clear();
			state.ItemSlots.AddRange(snapshot.Slots.Where(slot =>
				slot.Kind == CollectionViewSlotKind.Item || slot.Kind == CollectionViewSlotKind.Empty));
			state.Adapter.SetTotalCount(state.ItemSlots.Count);
		}
	}

	readonly record struct ReorderPosition(int Group, int Item);

	internal void UpdateItemSizingStrategy()
	{
		_measureFirstNode?.SetAreaChangeObserver(null);
		_measureFirstNode = null;
		_firstItemMainSize = null;
		foreach (var state in _groupStates.Values)
		foreach (var entry in state.Items.Values)
		{
			entry.Node.SetWidthAuto();
			entry.Node.SetHeightAuto();
			if (!IsHorizontalLayout)
				entry.Node.SetWidthPercent(1f);
			ApplyItemSizing(entry.Node);
		}
	}

	void ApplyItemSizing(ArkUINode node)
	{
		if (VirtualView.ItemSizingStrategy != ItemSizingStrategy.MeasureFirstItem)
		{
			if (IsHorizontalLayout)
				node.SetWidthAuto();
			else
				node.SetHeightAuto();
			return;
		}

		if (_firstItemMainSize is { } mainSize)
		{
			SetMainAxisSize(node, mainSize);
			return;
		}

		if (_measureFirstNode is not null)
			return;
		_measureFirstNode = node;
		node.SetAreaChangeObserver(() => CaptureFirstItemMainSize(node));
		CaptureFirstItemMainSize(node);
	}

	void CaptureFirstItemMainSize(ArkUINode node)
	{
		if (!ReferenceEquals(node, _measureFirstNode) || _firstItemMainSize.HasValue ||
			VirtualView.ItemSizingStrategy != ItemSizingStrategy.MeasureFirstItem)
			return;

		var measured = node.MeasuredSize;
		var pixels = IsHorizontalLayout ? measured.width : measured.height;
		if (pixels <= 0)
			return;
		var density = DeviceDisplay.Current.MainDisplayInfo.Density;
		if (density <= 0 || double.IsNaN(density) || double.IsInfinity(density))
			density = 1d;
		_firstItemMainSize = (float)(pixels / density);

		foreach (var state in _groupStates.Values)
		foreach (var entry in state.Items.Values)
			SetMainAxisSize(entry.Node, _firstItemMainSize.Value);
	}

	bool IsHorizontalLayout => VirtualView.ItemsLayout is ItemsLayout { Orientation: ItemsLayoutOrientation.Horizontal };

	void SetMainAxisSize(ArkUINode node, float value)
	{
		if (IsHorizontalLayout)
			node.SetWidth(value);
		else
			node.SetHeight(value);
	}

	private void DematerializeItem(GroupState state, nint nodeHandle)
	{
		DisposeReorderGesture(state, nodeHandle);
		if (!state.Items.Remove(nodeHandle, out var entry))
			return;
		if (ReferenceEquals(entry.Node, _measureFirstNode))
		{
			entry.Node.SetAreaChangeObserver(null);
			_measureFirstNode = null;
		}
		((IElement)entry.View).Handler = null;
		entry.Node.Dispose();
	}

	private void DematerializeGroup(nint nodeHandle)
	{
		if (!_groupStates.Remove(nodeHandle, out var state))
			return;
		DisposeGroupState(state);
	}

	private void DisposeGroupState(GroupState state)
	{
		foreach (var handle in state.ReorderGestures.Keys.ToArray())
			DisposeReorderGesture(state, handle);
		state.Node.ResetNodeAdapter();
		state.Adapter.Dispose();

		foreach (var entry in state.Items.Values)
		{
			if (ReferenceEquals(entry.Node, _measureFirstNode))
			{
				entry.Node.SetAreaChangeObserver(null);
				_measureFirstNode = null;
			}
			((IElement)entry.View).Handler = null;
			entry.Node.Dispose();
		}
		state.Items.Clear();

		if (state.HeaderView is not null && state.HeaderNode is not null)
		{
			((IElement)state.HeaderView).Handler = null;
			state.HeaderNode.Dispose();
		}
		if (state.FooterView is not null && state.FooterNode is not null)
		{
			((IElement)state.FooterView).Handler = null;
			state.FooterNode.Dispose();
		}
		state.Node.Dispose();
	}

	private sealed class GroupState
	{
		public GroupState(CollectionViewGroup data)
		{
			Data = data;
			Node = new ArkListItemGroup();
			Adapter = new ArkUINodeAdapter();
		}

		public CollectionViewGroup Data { get; set; }
		public ArkListItemGroup Node { get; }
		public ArkUINodeAdapter Adapter { get; }
		public List<CollectionViewSlot> ItemSlots { get; } = new();
		public Dictionary<nint, (ArkUINode Node, View View)> Items { get; } = new();
		public Dictionary<nint, ReorderGestureState> ReorderGestures { get; } = new();
		public ArkUINode? HeaderNode { get; set; }
		public View? HeaderView { get; set; }
		public ArkUINode? FooterNode { get; set; }
		public View? FooterView { get; set; }
	}
}

internal enum CollectionViewSlotKind
{
	Header,
	Item,
	Footer,
	Empty,
}

internal readonly record struct CollectionViewSlot(
	CollectionViewSlotKind Kind,
	object? Context,
	DataTemplate? Template);

internal sealed record CollectionViewGroup(
	object? Group,
	IReadOnlyList<CollectionViewSlot> Slots)
{
	internal IReadOnlyList<CollectionViewSlot> ItemSlots { get; } = Slots.Where(slot =>
		slot.Kind == CollectionViewSlotKind.Item || slot.Kind == CollectionViewSlotKind.Empty).ToArray();
}

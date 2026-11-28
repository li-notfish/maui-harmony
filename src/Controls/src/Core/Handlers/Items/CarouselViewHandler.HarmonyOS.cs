#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Handlers;
using HarmonyOS.Bindings.NativeNode;
using HarmonyOS.Interop;
using MCarouselView = Microsoft.Maui.Controls.CarouselView;
using ArkSwiper = HarmonyOS.ArkUI.Swiper;
using ArkUINode = HarmonyOS.Bindings.NativeNode.ArkUINodeBase;

namespace Microsoft.Maui.Controls.Handlers.Items;

/// <summary>Hosts CarouselView with ArkUI Swiper and synchronized Loop, Position, and CurrentItem.</summary>
public partial class CarouselViewHandler : ItemsViewHandler<CarouselView>
{
	private const float DefaultHeight = 200f;
	private bool _syncingFromPlatform;
	private ItemsUpdatingScrollMode _itemsUpdatingScrollMode;
	private readonly List<(ArkUINode Node, View View)> _live = new();
	private INotifyCollectionChanged? _observedItemsSource;
	private int _itemsVersion;

	private ArkSwiper Swiper => (ArkSwiper)PlatformView;

	protected override ArkSwiper CreatePlatformView() => new();

	protected override void ConnectHandler(ArkUINodeBase platformView)
	{
		UpdateItemsUpdatingScrollMode();
		base.ConnectHandler(platformView);
		((ArkSwiper)platformView).Change += OnSwiperChange;
		UpdateItemsSourceSubscription(false);
		SyncAll();
	}

	protected override void DisconnectHandler(ArkUINodeBase platformView)
	{
		var swiper = (ArkSwiper)platformView;
		swiper.Change -= OnSwiperChange;
		_itemsVersion++;
		UnhookItemsSource();
		swiper.RemoveAllChildren();
		ItemsViewMaterializer.DisposeAll(_live);
		base.DisconnectHandler(platformView);
	}

	public static void MapItems(CarouselViewHandler handler, MCarouselView view)
		=> handler.UpdateItemsSourceSubscription(true);

	public static void MapItemsLayout(CarouselViewHandler handler, MCarouselView view)
		=> handler.UpdateLayout();

	public static void MapLoop(CarouselViewHandler handler, MCarouselView view)
		=> handler.Swiper.Loop = view.Loop;

	public static void MapIsSwipeEnabled(CarouselViewHandler handler, MCarouselView view)
		=> handler.Swiper.DisableSwipe = !view.IsSwipeEnabled;

	public static void MapIsBounceEnabled(CarouselViewHandler handler, MCarouselView view)
		=> handler.Swiper.EdgeEffect = view.IsBounceEnabled
			? ArkUI_EdgeEffect.ARKUI_EDGE_EFFECT_SPRING
			: ArkUI_EdgeEffect.ARKUI_EDGE_EFFECT_NONE;

	public static void MapPeekAreaInsets(CarouselViewHandler handler, MCarouselView view)
		=> handler.UpdatePeekAreaInsets();

	public static void MapCurrentItem(CarouselViewHandler handler, MCarouselView view)
		=> handler.SyncIndexFromCurrentItem();

	public static void MapPosition(CarouselViewHandler handler, MCarouselView view)
		=> handler.SyncIndexFromPosition();

	void UpdateLayout()
	{
		var vertical = VirtualView.ItemsLayout is LinearItemsLayout { Orientation: ItemsLayoutOrientation.Vertical };
		Swiper.Vertical = vertical;
		UpdatePeekAreaInsets();
	}

	void UpdateItemsSourceSubscription(bool rebuild)
	{
		var source = VirtualView.ItemsSource as INotifyCollectionChanged;
		if (!ReferenceEquals(_observedItemsSource, source))
		{
			UnhookItemsSource();
			_observedItemsSource = source;
			if (source is not null)
				source.CollectionChanged += OnItemsSourceCollectionChanged;
		}

		if (rebuild)
			Rebuild();
	}

	void UnhookItemsSource()
	{
		if (_observedItemsSource is not null)
			_observedItemsSource.CollectionChanged -= OnItemsSourceCollectionChanged;
		_observedItemsSource = null;
	}

	void OnItemsSourceCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		var version = ++_itemsVersion;
		MainThreadDispatcher.TryPost(() =>
		{
			if (version == _itemsVersion && PlatformView is not null)
				Rebuild();
		});
	}

	void UpdatePeekAreaInsets()
	{
		var insets = VirtualView.PeekAreaInsets;
		if (VirtualView.ItemsLayout is LinearItemsLayout { Orientation: ItemsLayoutOrientation.Vertical })
			Swiper.SetPeekMargins(ToMargin(insets.Top), ToMargin(insets.Bottom));
		else
			Swiper.SetPeekMargins(ToMargin(insets.Left), ToMargin(insets.Right));
	}

	static float ToMargin(double value) =>
		(float)(double.IsNaN(value) || double.IsInfinity(value) ? 0d : Math.Max(0d, value));

	private void SyncAll()
	{
		Swiper.Loop = VirtualView.Loop;
		Swiper.DisableSwipe = !VirtualView.IsSwipeEnabled;
		MapIsBounceEnabled(this, VirtualView);
		UpdateLayout();
		SyncIndexFromPosition();
	}

	private void SyncIndexFromPosition()
	{
		if (_syncingFromPlatform) return;
		_syncingFromPlatform = true;
		try { Swiper.CurrentIndex = Math.Max(0, VirtualView.Position); }
		finally { _syncingFromPlatform = false; }
	}

	private void SyncIndexFromCurrentItem()
	{
		if (_syncingFromPlatform) return;
		if (VirtualView.ItemsSource is not System.Collections.IList list || VirtualView.CurrentItem is null)
			return;
		for (int i = 0; i < list.Count; i++)
		{
			if (ReferenceEquals(list[i], VirtualView.CurrentItem))
			{
				_syncingFromPlatform = true;
				try { Swiper.CurrentIndex = i; }
				finally { _syncingFromPlatform = false; }
				return;
			}
		}
	}

	private void OnSwiperChange(ArkUINodeEvent e)
	{
		if (_syncingFromPlatform) return;
		int index = e.ComponentData(0).i32;
		_syncingFromPlatform = true;
		try
		{
			VirtualView.Position = Math.Max(0, index);
			if (VirtualView.ItemsSource is System.Collections.IList items
				&& index >= 0 && index < items.Count
				&& !ReferenceEquals(VirtualView.CurrentItem, items[index]))
			{
				VirtualView.CurrentItem = items[index];
			}
		}
		finally { _syncingFromPlatform = false; }
	}

	internal override void UpdateItems() => Rebuild();

	internal void UpdateItemsUpdatingScrollMode()
		=> _itemsUpdatingScrollMode = VirtualView.ItemsUpdatingScrollMode;

	private void Rebuild()
	{
		var previousCurrentItem = VirtualView.CurrentItem;
		if (VirtualView.HeightRequest <= 0)
			VirtualView.HeightRequest = DefaultHeight;
		ItemsViewMaterializer.Rebuild(
			PlatformView, VirtualView.ItemsSource, VirtualView.ItemTemplate, _live, fillHeight: true, MauiContext!);
		SyncAll();

		if (_itemsUpdatingScrollMode == ItemsUpdatingScrollMode.KeepLastItemInView)
		{
			SetPositionAfterItemsUpdate(Math.Max(0, _live.Count - 1));
		}
		else if (_itemsUpdatingScrollMode == ItemsUpdatingScrollMode.KeepItemsInView && previousCurrentItem is not null)
		{
			var index = _live.FindIndex(entry => ReferenceEquals(entry.View.BindingContext, previousCurrentItem));
			if (index < 0)
				index = _live.FindIndex(entry => Equals(entry.View.BindingContext, previousCurrentItem));
			if (index >= 0)
				SetPositionAfterItemsUpdate(index);
		}
	}

	void SetPositionAfterItemsUpdate(int index)
	{
		if (_syncingFromPlatform)
			return;
		_syncingFromPlatform = true;
		try
		{
			index = _live.Count == 0 ? 0 : Math.Clamp(index, 0, _live.Count - 1);
			VirtualView.Position = index;
			VirtualView.CurrentItem = _live.Count == 0 ? null : _live[index].View.BindingContext;
			Swiper.CurrentIndex = index;
		}
		finally
		{
			_syncingFromPlatform = false;
		}
	}
}

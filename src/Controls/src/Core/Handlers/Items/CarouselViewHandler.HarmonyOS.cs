#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Handlers;
using HarmonyOS.Bindings.NativeNode;
using MCarouselView = Microsoft.Maui.Controls.CarouselView;
using ArkSwiper = HarmonyOS.ArkUI.Swiper;
using ArkUINode = HarmonyOS.Bindings.NativeNode.ArkUINodeBase;

namespace Microsoft.Maui.Controls.Handlers.Items;

/// <summary>Hosts CarouselView with ArkUI Swiper and synchronized Loop, Position, and CurrentItem.</summary>
public partial class CarouselViewHandler : ItemsViewHandler<CarouselView>
{
	private const float DefaultHeight = 200f;
	private bool _syncingFromPlatform;
	private readonly List<(ArkUINode Node, View View)> _live = new();

	private ArkSwiper Swiper => (ArkSwiper)PlatformView;

	protected override ArkSwiper CreatePlatformView() => new();

	protected override void ConnectHandler(ArkUINodeBase platformView)
	{
		base.ConnectHandler(platformView);
		((ArkSwiper)platformView).Change += OnSwiperChange;
		SyncAll();
	}

	protected override void DisconnectHandler(ArkUINodeBase platformView)
	{
		var swiper = (ArkSwiper)platformView;
		swiper.Change -= OnSwiperChange;
		swiper.RemoveAllChildren();
		ItemsViewMaterializer.DisposeAll(_live);
		base.DisconnectHandler(platformView);
	}

	public static void MapItems(CarouselViewHandler handler, MCarouselView view)
		=> handler.Rebuild();

	public static void MapLoop(CarouselViewHandler handler, MCarouselView view)
		=> handler.Swiper.Loop = view.Loop;

	public static void MapIsSwipeEnabled(CarouselViewHandler handler, MCarouselView view)
		=> handler.Swiper.DisableSwipe = !view.IsSwipeEnabled;

	public static void MapCurrentItem(CarouselViewHandler handler, MCarouselView view)
		=> handler.SyncIndexFromCurrentItem();

	public static void MapPosition(CarouselViewHandler handler, MCarouselView view)
		=> handler.SyncIndexFromPosition();

	private void SyncAll()
	{
		Swiper.Loop = VirtualView.Loop;
		Swiper.DisableSwipe = !VirtualView.IsSwipeEnabled;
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

	private void Rebuild()
	{
		if (VirtualView.HeightRequest <= 0)
			VirtualView.HeightRequest = DefaultHeight;
		ItemsViewMaterializer.Rebuild(
			PlatformView, VirtualView.ItemsSource, VirtualView.ItemTemplate, _live, fillHeight: true, MauiContext!);
	}

	[MissingMapper]
	public static void MapIsBounceEnabled(CarouselViewHandler handler, CarouselView view) { }

	[MissingMapper]
	public static void MapPeekAreaInsets(CarouselViewHandler handler, CarouselView view) { }
}

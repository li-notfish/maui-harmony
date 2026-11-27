#nullable enable
#pragma warning disable CS0618 // Compatibility Cell types are intentionally supported by these renderers.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Internals;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using HarmonyOS.Bindings.NativeNode;
using ArkImage = HarmonyOS.ArkUI.Image;
using ArkTextCellView = HarmonyOS.ArkUI.TextCellView;
using ArkImageCellView = HarmonyOS.ArkUI.ImageCellView;
using ArkEntryCellView = HarmonyOS.ArkUI.EntryCellView;
using ArkSwitchCellView = HarmonyOS.ArkUI.SwitchCellView;
using ArkViewCellView = HarmonyOS.ArkUI.ViewCellView;
using ArkText = HarmonyOS.ArkUI.Text;
using ArkTextInput = HarmonyOS.ArkUI.TextInput;
using ArkToggle = HarmonyOS.ArkUI.Toggle;
using ArkUINode = HarmonyOS.Bindings.NativeNode.ArkUINodeBase;

namespace Microsoft.Maui.Controls.Handlers.Compatibility;

public class TextCellRenderer : ElementHandler<TextCell, ArkTextCellView>
{
	public static PropertyMapper<TextCell, TextCellRenderer> Mapper =
		new(ElementHandler.ElementMapper)
		{
			[nameof(TextCell.Text)] = Rebuild,
			[nameof(TextCell.Detail)] = Rebuild,
			[nameof(TextCell.TextColor)] = Rebuild,
			[nameof(TextCell.DetailColor)] = Rebuild,
			[nameof(Cell.IsEnabled)] = Rebuild,
		};

	public TextCellRenderer() : base(Mapper) { }

	protected override ArkTextCellView CreatePlatformElement() => new();

	public static void Rebuild(TextCellRenderer handler, TextCell view)
	{
		handler.PlatformView.Enabled = view.IsEnabled;
		handler.PlatformView.SetContent(
			view.Text,
			view.Detail,
			(float)HarmonyControlDefaults.TextFontSizeDefault,
			(float)HarmonyControlDefaults.DetailTextFontSizeDefault,
			view.TextColor?.ToUint(),
			view.DetailColor?.ToUint());
	}
}

public class ImageCellRenderer : ElementHandler<ImageCell, ArkImageCellView>, IImageSourcePart
{
	public static PropertyMapper<ImageCell, ImageCellRenderer> Mapper =
		new(ElementHandler.ElementMapper)
		{
			[nameof(ImageCell.ImageSource)] = MapImageSource,
			[nameof(TextCell.Text)] = MapText,
			[nameof(TextCell.Detail)] = MapDetail,
		};

	private ArkImage _image = null!;
	private ArkText _text = null!;
	private ArkText _detail = null!;

	public ImageCellRenderer() : base(Mapper) { }

	protected override ArkImageCellView CreatePlatformElement()
	{
		var view = new ArkImageCellView();
		view.Label.FontSize = (float)HarmonyControlDefaults.TextFontSizeDefault;
		view.DetailLabel.FontSize = (float)HarmonyControlDefaults.DetailTextFontSizeDefault;
		_image = view.Image;
		_text = view.Label;
		_detail = view.DetailLabel;
		return view;
	}

	public IImageSource? Source => VirtualView?.ImageSource;
	public bool IsAnimationPlaying => false;
	public void UpdateIsLoading(bool isLoading) { }

	public static void MapImageSource(ImageCellRenderer handler, ImageCell view) =>
		handler.UpdateImageSourceAsync().FireAndForget(handler);

	async Task UpdateImageSourceAsync()
	{
		if (Source is null)
		{
			SetImageSource(null);
			return;
		}

		await this.UpdateSourceAsync(
			_image,
			this.GetRequiredService<IImageSourceServiceProvider>(),
			SetImageSource).ConfigureAwait(false);
	}

	void SetImageSource(MauiImageSource? platformImage) =>
		_image.Src = platformImage?.ResourceUrl ?? string.Empty;

	public static void MapText(ImageCellRenderer handler, ImageCell view)
		=> handler._text.Content = view.Text ?? string.Empty;

	public static void MapDetail(ImageCellRenderer handler, ImageCell view)
		=> handler._detail.Content = view.Detail ?? string.Empty;
}

public class EntryCellRenderer : ElementHandler<EntryCell, ArkEntryCellView>
{
	public static PropertyMapper<EntryCell, EntryCellRenderer> Mapper =
		new(ElementHandler.ElementMapper)
		{
			[nameof(EntryCell.Label)] = MapLabel,
			[nameof(EntryCell.Text)] = MapText,
			[nameof(EntryCell.Placeholder)] = MapPlaceholder,
			[nameof(EntryCell.LabelColor)] = MapLabelColor,
			[nameof(Cell.IsEnabled)] = MapIsEnabled,
		};

	private ArkText _label = null!;
	private ArkTextInput _input = null!;
	private bool _updatingText;

	public EntryCellRenderer() : base(Mapper) { }

	protected override ArkEntryCellView CreatePlatformElement()
	{
		var view = new ArkEntryCellView();
		view.Label.FontSize = (float)HarmonyControlDefaults.TextFontSizeDefault;
		_label = view.Label;
		_input = view.Input;
		return view;
	}

	protected override void ConnectHandler(ArkEntryCellView platformView)
	{
		base.ConnectHandler(platformView);
		_input.TextChange += OnTextChange;
	}

	protected override void DisconnectHandler(ArkEntryCellView platformView)
	{
		_input.TextChange -= OnTextChange;
		base.DisconnectHandler(platformView);
	}

	public static void MapLabel(EntryCellRenderer handler, EntryCell view)
		=> handler._label.Content = view.Label ?? string.Empty;

	public static void MapText(EntryCellRenderer handler, EntryCell view)
	{
		if (!handler._updatingText)
			handler.SetNativeText(view.Text ?? string.Empty);
	}

	private void SetNativeText(string text)
	{
		_updatingText = true;
		try
		{
			_input.Text = text;
		}
		finally
		{
			_updatingText = false;
		}
	}

	private void OnTextChange(ArkUINodeEvent e)
	{
		if (_updatingText || VirtualView is not { } cell)
			return;

		if (!cell.IsEnabled)
		{
			SetNativeText(cell.Text ?? string.Empty);
			return;
		}

		var text = e.GetString() ?? string.Empty;
		if (cell.Text == text)
			return;

		_updatingText = true;
		try
		{
			cell.SetValue(EntryCell.TextProperty, text, specificity: SetterSpecificity.FromHandler);
		}
		finally
		{
			_updatingText = false;
			SetNativeText(cell.Text ?? string.Empty);
		}
	}

	public static void MapPlaceholder(EntryCellRenderer handler, EntryCell view)
		=> handler._input.Placeholder = view.Placeholder ?? string.Empty;

	public static void MapLabelColor(EntryCellRenderer handler, EntryCell view)
	{
		if (view.LabelColor is { } c)
			handler._label.SetFontColor(c);
	}

	public static void MapIsEnabled(EntryCellRenderer handler, EntryCell view)
	{
		handler.PlatformView.Enabled = view.IsEnabled;
		handler._input.Enabled = view.IsEnabled;
	}
}

public class ViewCellRenderer : ElementHandler<ViewCell, ArkViewCellView>
{
	public static PropertyMapper<ViewCell, ViewCellRenderer> Mapper =
		new(ElementHandler.ElementMapper)
		{
			[nameof(ViewCell.View)] = MapView,
		};

	private IElementHandler? _childHandler;

	public ViewCellRenderer() : base(Mapper) { }

	protected override ArkViewCellView CreatePlatformElement() => new();

	protected override void DisconnectHandler(ArkViewCellView platformView)
	{
		if (_childHandler is not null)
			DisposeContent(_childHandler, platformView);
		base.DisconnectHandler(platformView);
	}

	static void DisposeContent(IElementHandler handler, ArkUINode container)
	{
		var platformNode = handler.PlatformView as ArkUINode;
		if (platformNode is not null)
			container.RemoveChild(platformNode);
		if (handler.VirtualView is IElement element)
			element.Handler = null;
		platformNode?.Dispose();
	}

	public static void MapView(ViewCellRenderer handler, ViewCell view)
	{
		if (handler._childHandler is not null)
			DisposeContent(handler._childHandler, handler.PlatformView);
		if (view.View is IView content)
		{
			var childHandler = content.ToHandler(handler.MauiContext!);
			handler._childHandler = childHandler;
			if (childHandler.PlatformView is ArkUINode node)
				handler.PlatformView.SetContent(node);
		}
	}
}

public class SwitchCellRenderer : ElementHandler<SwitchCell, ArkSwitchCellView>
{
	public static PropertyMapper<SwitchCell, SwitchCellRenderer> Mapper =
		new(ElementHandler.ElementMapper)
		{
			[nameof(SwitchCell.Text)] = MapText,
			[nameof(SwitchCell.On)] = MapOn,
			[nameof(SwitchCell.OnColor)] = MapOnColor,
			[nameof(Cell.IsEnabled)] = MapIsEnabled,
		};

	private ArkText _text = null!;
	private ArkToggle _toggle = null!;
	private bool _updatingToggle;

	public SwitchCellRenderer() : base(Mapper) { }

	protected override void ConnectHandler(ArkSwitchCellView platformView)
	{
		base.ConnectHandler(platformView);
		platformView.Toggle.Toggled += OnToggled;
	}

	protected override void DisconnectHandler(ArkSwitchCellView platformView)
	{
		platformView.Toggle.Toggled -= OnToggled;
		base.DisconnectHandler(platformView);
	}

	protected override ArkSwitchCellView CreatePlatformElement()
	{
		var view = new ArkSwitchCellView();
		view.Label.FontSize = (float)HarmonyControlDefaults.TextFontSizeDefault;
		_text = view.Label;
		_toggle = view.Toggle;
		return view;
	}

	public static void MapText(SwitchCellRenderer handler, SwitchCell view)
		=> handler._text.Content = view.Text ?? string.Empty;

	public static void MapOn(SwitchCellRenderer handler, SwitchCell view)
	{
		if (!handler._updatingToggle)
			handler.SetNativeOn(view.On);
	}

	public static void MapIsEnabled(SwitchCellRenderer handler, SwitchCell view)
	{
		handler.PlatformView.Enabled = view.IsEnabled;
		handler._toggle.Enabled = view.IsEnabled;
		if (!view.IsEnabled)
			handler.SetNativeOn(view.On);
	}

	void OnToggled(ArkUINodeEvent e)
	{
		if (_updatingToggle || VirtualView is not SwitchCell view)
			return;

		var isOn = e.ComponentData(0).i32 == 1;
		if (!view.IsEnabled)
		{
			SetNativeOn(view.On);
			return;
		}

		_updatingToggle = true;
		try
		{
			view.SetValue(SwitchCell.OnProperty, isOn, SetterSpecificity.FromHandler);
		}
		finally
		{
			_updatingToggle = false;
			SetNativeOn(view.On);
		}
	}

	void SetNativeOn(bool isOn)
	{
		_updatingToggle = true;
		try
		{
			_toggle.IsOn = isOn;
		}
		finally
		{
			_updatingToggle = false;
		}
	}

	public static void MapOnColor(SwitchCellRenderer handler, SwitchCell view)
	{
		if (view.OnColor is { } c)
			handler._toggle.SetSelectedColor(
				(byte)(c.Red * 255),
				(byte)(c.Green * 255),
				(byte)(c.Blue * 255),
				(byte)(c.Alpha * 255));
	}
}
#pragma warning restore CS0618

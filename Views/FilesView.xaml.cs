using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NotchWin.Controls;
using NotchWin.Services;

namespace NotchWin.Views;

internal sealed class ShelfItem(string path) : INotifyPropertyChanged
{
    public string Path { get; } = path;

    /// <summary>A drive such as D:\ has no name of its own.</summary>
    public string Name { get; } = System.IO.Path.GetFileName(path.TrimEnd('\\')) is { Length: > 0 } name ? name : path;

    public string ShortName => _shortName ??= Shorten(Name, 71);
    private string? _shortName;

    public ImageSource? Picture
    {
        get => _picture;
        set { _picture = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Picture))); }
    }
    private ImageSource? _picture;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Long names are cut in the middle, because the end tells what kind of file it is.</summary>
    internal static string Shorten(string name, double width)
    {
        bool Fits(string s) => new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ink.Regular, 11, Brushes.White, 1).Width <= width;
        if (Fits(name)) return name;
        int end = Math.Min(8, Math.Max(System.IO.Path.GetExtension(name).Length + 1, 3));
        for (int start = Math.Min(name.Length - end - 1, 30); start > 1; start--)
        {
            var s = name[..start].TrimEnd() + "…" + name[^end..];
            if (Fits(s)) return s;
        }
        return name[..1] + "…" + name[^end..];
    }
}

internal sealed partial class FilesView : UserControl
{
    private const int PicturePixels = 128;

    private readonly ObservableCollection<ShelfItem> _items = new();
    private Point _pressedAt;
    private string[]? _pressed;

    public FilesView()
    {
        InitializeComponent();
        List.ItemsSource = _items;
        _items.CollectionChanged += (_, _) => ShowCount();
        PreviewMouseMove += OnMouseMoved;
        PreviewMouseLeftButtonUp += (_, _) => _pressed = null;
    }

    /// <summary>A file is on its way out of the notch.</summary>
    public bool DraggingOut { get; private set; }

    public IReadOnlyList<ShelfItem> Items => _items;

    /// <summary>Shows where to let go while files hover over the notch.</summary>
    public bool Expecting
    {
        set
        {
            _expecting = value;
            DropTitle.Text = value ? "Let go to keep them here" : "Drop files here";
            DropOutline.Stroke = value ? (Brush)FindResource("Light") : new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x5E));
            ShowShelfOrZone();
        }
    }
    private bool _expecting;

    private void ShowShelfOrZone()
    {
        bool zone = _expecting || _items.Count == 0;
        DropZone.Visibility = zone ? Visibility.Visible : Visibility.Hidden;
        Shelf.Visibility = zone ? Visibility.Hidden : Visibility.Visible;
    }

    public void Add(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            if (_items.Any(i => string.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase))) continue;
            var item = new ShelfItem(path);
            _items.Add(item);
            _ = LoadPictureAsync(item);
        }
    }

    /// <summary>For demos: a file that doesn't exist, with a picture to show for it.</summary>
    internal void Add(string path, ImageSource picture) => _items.Add(new ShelfItem(path) { Picture = picture });

    private static async Task LoadPictureAsync(ShelfItem item) =>
        item.Picture = await ShellPicture.LoadAsync(item.Path, PicturePixels) ?? (ImageSource)NoPicture.Value;

    /// <summary>A plain sheet of paper, for a file that Windows can't show, e.g. on a network drive that is gone.</summary>
    private static readonly Lazy<DrawingImage> NoPicture = new(() =>
    {
        var glyph = new FormattedText("\uE8A5", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ink.Icons, 46, Brushes.White, 1);
        var image = new DrawingImage(new GeometryDrawing(Ink.Of(0xA6A6AE), null, glyph.BuildGeometry(default)));
        image.Freeze();
        return image;
    });

    private void ShowCount()
    {
        CountText.Text = _items.Count.ToString();
        CountLabel.Text = _items.Count == 1 ? "file" : "files";
        ShowShelfOrZone();
    }

    /// <summary>Files that were moved or deleted meanwhile can't be dragged anywhere, so they leave the shelf.</summary>
    public async Task RemoveMissingAsync()
    {
        // Not on the UI thread: a file on a network drive that is gone takes seconds to answer
        var items = _items.ToList();
        var missing = await Task.Run(() => items.Where(i => !System.IO.Path.Exists(i.Path)).ToList());
        if (DraggingOut) return;
        foreach (var item in missing) _items.Remove(item);
    }

    private static ShelfItem? ItemAt(object source) => (source as FrameworkElement)?.DataContext as ShelfItem;

    private static bool IsInButton(object source)
    {
        for (var d = source as DependencyObject; d != null; d = VisualTreeHelper.GetParent(d)) if (d is Button) return true;
        return false;
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (ItemAt(sender) is { } item) _items.Remove(item);
    }

    private void Clear_Click(object sender, RoutedEventArgs e) => _items.Clear();

    private void List_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (IsInButton(e.OriginalSource) || ItemAt(e.OriginalSource) is not { } item) return;
        _pressed = null;
        try { Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true }); }
        catch (Exception ex)
        {
            Log.Error("A file could not be opened", ex);
            _ = RemoveMissingAsync();
        }
    }

    private void List_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _pressedAt = e.GetPosition(this);
        _pressed = !IsInButton(e.OriginalSource) && ItemAt(e.OriginalSource) is { } item ? new[] { item.Path } : null;
    }

    private void DragAll_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _pressedAt = e.GetPosition(this);
        _pressed = _items.Select(i => i.Path).ToArray();
    }

    private void OnMouseMoved(object sender, MouseEventArgs e)
    {
        if (_pressed == null) return;
        if (e.LeftButton != MouseButtonState.Pressed) { _pressed = null; return; }
        var moved = e.GetPosition(this) - _pressedAt;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        var paths = _pressed;
        _pressed = null;
        DraggingOut = true;
        try { DragDrop.DoDragDrop(this, new DataObject(DataFormats.FileDrop, paths), DragDropEffects.Copy); }
        catch (Exception ex) { Log.Error("Files could not be dragged", ex); }
        finally { DraggingOut = false; }
    }
}

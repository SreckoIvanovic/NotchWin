using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NotchWin.Services;

namespace NotchWin.Views;

internal sealed partial class NotificationsView : UserControl
{
    /// <summary>One notification as it reads in the list.</summary>
    internal sealed record Row(NotifItem Item, string When)
    {
        public ImageSource? Icon => Item.Icon;
        public string Title => Item.Title.Length > 0 ? Item.Title : Item.App;

        /// <summary>The text in one line; without a text it says who sent it.</summary>
        public string Line => Item.HasBody ? string.Join(' ', Item.Body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) : Item.App;
    }

    private List<Row>? _rows;

    public event Action<NotifItem>? Open, Remove;
    public event Action? ClearAll, AllowAccess;

    public NotificationsView()
    {
        InitializeComponent();
        Show(Array.Empty<NotifItem>(), allowed: true, DateTime.Now);
    }

    public void Show(IReadOnlyList<NotifItem> all, bool allowed, DateTime now)
    {
        var rows = all.Select(n => new Row(n, Formatting.When(n.Time, now, CultureInfo.CurrentCulture))).ToList();
        bool any = rows.Count > 0 && allowed;
        Some.Visibility = any ? Visibility.Visible : Visibility.Hidden;
        None.Visibility = any ? Visibility.Hidden : Visibility.Visible;
        AccessButton.Visibility = allowed ? Visibility.Collapsed : Visibility.Visible;
        (NoneTitle.Text, NoneText.Text) = allowed
            ? ("No notifications", "New ones drop out of the notch and are kept here.")
            : ("NotchWin can't see your notifications", "Turn on notification access in Windows Settings to see them here.");

        // Filling in an unchanged list every two seconds would cost CPU and lose the scroll position
        if (_rows != null && _rows.SequenceEqual(rows)) return;
        List.ItemsSource = _rows = rows;
        CountText.Text = rows.Count.ToString();
        CountLabel.Text = rows.Count == 1 ? "notification" : "notifications";
    }

    private static NotifItem? ItemOf(object sender) => ((sender as FrameworkElement)?.DataContext as Row)?.Item;

    private void Row_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (ItemOf(sender) is { } item) Open?.Invoke(item);
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item) Remove?.Invoke(item);
    }

    private void Clear_Click(object sender, RoutedEventArgs e) => ClearAll?.Invoke();
    private void Access_Click(object sender, RoutedEventArgs e) => AllowAccess?.Invoke();
}

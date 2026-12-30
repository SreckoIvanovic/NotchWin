using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using NotchWin.Controls;

namespace NotchWin.Views;

internal sealed partial class ConnectionsView : UserControl
{
    /// <summary>One line. It stays the same one while something about it changes, so the list never jumps.</summary>
    internal sealed class Row(Connection it) : INotifyPropertyChanged
    {
        private static readonly PropertyChangedEventArgs Everything = new("");

        private Connection _it = it;

        public Connection It
        {
            get => _it;
            set
            {
                if (_it == value) return;
                _it = value;
                PropertyChanged?.Invoke(this, Everything);
            }
        }

        public bool CanBeChosen => It.Action.Length > 0;
        public double Part => (It.Percent ?? 0) / 100.0;
        public string PercentText => It.Percent + "%";
        public bool Low => It.Percent <= BatteryIcon.LowPercent;

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private readonly ObservableCollection<Row> _rows = new();
    private ConnectionList _list;

    public ConnectionsView()
    {
        InitializeComponent();
        List.ItemsSource = _rows;
    }

    public event Action<Connection>? Chosen;
    public event Action? Back, More, AllowAccess;

    /// <summary>Another list is about to be seen. Its content comes as soon as Windows has answered.</summary>
    public void Start(ConnectionList list)
    {
        _list = list;
        _rows.Clear();
        TitleText.Text = list == ConnectionList.Wifi ? "Wi\u2011Fi" : "Bluetooth";
        CountText.Text = "";
        AutomationProperties.SetName(List, list == ConnectionList.Wifi ? "Networks in range" : "Paired devices");
        None.Visibility = Visibility.Hidden;
    }

    /// <param name="all">Null when Windows doesn't let NotchWin see them.</param>
    /// <param name="looking">Windows is still looking around, so none yet doesn't mean that there are none.</param>
    public void Show(IReadOnlyList<Connection>? all, bool looking = false)
    {
        bool allowed = all != null;
        all ??= Array.Empty<Connection>();
        // What is there keeps its place, and what is new comes to the end: nothing moves away from under the mouse
        for (int i = _rows.Count - 1; i >= 0; i--)
            if (all.All(c => c.Id != _rows[i].It.Id)) _rows.RemoveAt(i);
        foreach (var c in all)
            if (_rows.FirstOrDefault(r => r.It.Id == c.Id) is { } row) row.It = c;
            else _rows.Add(new Row(c));

        bool wifi = _list == ConnectionList.Wifi;
        CountText.Text = all.Count == 0 ? "" : $"{all.Count} {(wifi ? "network" : "device")}{(all.Count == 1 ? "" : "s")}";
        None.Visibility = all.Count == 0 ? Visibility.Visible : Visibility.Hidden;
        (NoneTitle.Text, NoneText.Text) = (allowed, wifi) switch
        {
            (false, _) => ("NotchWin can't see the networks", "Windows shows them only to apps that may use your location."),
            (_, true) when looking => ("Looking for networks", "This takes a few seconds."),
            (_, true) => ("No networks in range", "As soon as there is one, it shows up here."),
            _ => ("No paired devices", "Pair one in Windows Settings to see it here."),
        };
        AccessButton.Visibility = allowed ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Row_Click(object sender, RoutedEventArgs e) => Chosen?.Invoke(((Row)((FrameworkElement)sender).DataContext).It);
    private void Back_Click(object sender, RoutedEventArgs e) => Back?.Invoke();
    private void More_Click(object sender, RoutedEventArgs e) => More?.Invoke();
    private void Access_Click(object sender, RoutedEventArgs e) => AllowAccess?.Invoke();
}

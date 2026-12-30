using System.Globalization;
using System.Windows.Media;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace NotchWin.Services;

/// <param name="AppId">What Windows calls the app that sent it (its AppUserModelID); empty when it doesn't say.</param>
public sealed record NotifItem(uint Id, string App, string Title, string Body, DateTime Time, ImageSource? Icon, string AppId = "")
{
    public string Header => App.Length > 0 ? $"{App} · {When}" : When;
    private string When => Formatting.When(Time, DateTime.Now, CultureInfo.CurrentCulture);
    public bool HasBody => Body.Length > 0;
}

public sealed class NotificationService
{
    private UserNotificationListener? _listener;
    private readonly Dictionary<uint, NotifItem> _cache = new();
    private readonly HashSet<uint> _dismissed = new();
    private HashSet<uint> _lastIds = new();
    private bool _first = true;
    private bool _busy;
    private int _generation;

    /// <summary>False when people turned off the access in Windows Settings.</summary>
    public bool Allowed { get; private set; }

    /// <summary>Windows may ask for permission the first time.</summary>
    public async Task InitAsync()
    {
        try
        {
            _listener = UserNotificationListener.Current;
            Allowed = await _listener.RequestAccessAsync() == UserNotificationListenerAccessStatus.Allowed;
        }
        catch (Exception ex) { Log.Error("Notifications can't be read", ex); }
    }

    private bool CheckAccess()
    {
        try { return _listener?.GetAccessStatus() == UserNotificationListenerAccessStatus.Allowed; }
        catch (Exception ex)
        {
            Log.Error("Notification access could not be checked", ex);
            return false;
        }
    }

    public async Task<(List<NotifItem> all, List<NotifItem> fresh)?> PollAsync()
    {
        // It can be turned on or off in Windows Settings at any time, without a restart
        if (!Allowed) Allowed = CheckAccess();
        if (!Allowed || _listener == null || _busy) return null;
        _busy = true;
        int gen = _generation;
        try
        {
            var list = await _listener.GetNotificationsAsync(NotificationKinds.Toast);
            if (gen != _generation) return null;

            var all = new List<NotifItem>();
            var fresh = new List<NotifItem>();
            var ids = new HashSet<uint>();

            foreach (var n in list)
            {
                ids.Add(n.Id);
                if (_dismissed.Contains(n.Id)) continue;
                if (!_cache.TryGetValue(n.Id, out var item))
                {
                    item = await ParseAsync(n);
                    _cache[n.Id] = item;
                    if (!_first) fresh.Add(item);
                }
                all.Add(item);
            }

            if (gen != _generation) return null;

            foreach (var gone in _cache.Keys.Where(k => !ids.Contains(k)).ToList()) _cache.Remove(gone);
            _dismissed.IntersectWith(ids);
            _lastIds = ids;
            _first = false;
            return (all.OrderByDescending(x => x.Time).ToList(), fresh);
        }
        catch (Exception ex)
        {
            Log.Error("Notifications could not be read", ex);
            Allowed = CheckAccess();
            return null;
        }
        finally { _busy = false; }
    }

    public void Remove(uint id)
    {
        _generation++;
        _dismissed.Add(id);
        _cache.Remove(id);
        try { _listener?.RemoveNotification(id); }
        catch (Exception ex) { Log.Error("A notification could not be removed", ex); }
    }

    public void ClearAll()
    {
        _generation++;
        var ids = _lastIds.Concat(_cache.Keys).ToHashSet();
        _dismissed.UnionWith(ids);
        _cache.Clear();
        try { _listener?.ClearNotifications(); }
        catch (Exception ex)
        {
            Log.Error("Notifications could not be cleared at once", ex);
            foreach (var id in ids) Remove(id);
        }
    }

    private static async Task<NotifItem> ParseAsync(UserNotification n)
    {
        string app = "", appId = "";
        ImageSource? icon = null;
        // Windows doesn't know every app that sends notifications, and then each of these can fail
        try { app = n.AppInfo?.DisplayInfo?.DisplayName ?? ""; } catch { }
        try { appId = n.AppInfo?.AppUserModelId ?? ""; } catch { }
        try { icon = await ImageUtil.LoadAsync(n.AppInfo?.DisplayInfo?.GetLogo(new Windows.Foundation.Size(64, 64)), maxPixels: 96); } catch { }

        var texts = new List<string>();
        try
        {
            var binding = n.Notification?.Visual?.GetBinding(KnownNotificationBindings.ToastGeneric);
            if (binding != null)
                texts = binding.GetTextElements().Select(t => t.Text?.Trim() ?? "").Where(t => t.Length > 0).ToList();
        }
        catch (Exception ex) { Log.Error("The text of a notification could not be read", ex); }

        string title = texts.FirstOrDefault() ?? (app.Length > 0 ? app : "Notification");
        string body = string.Join(" — ", texts.Skip(1));
        return new NotifItem(n.Id, app, title, body, n.CreationTime.LocalDateTime, icon, appId);
    }
}

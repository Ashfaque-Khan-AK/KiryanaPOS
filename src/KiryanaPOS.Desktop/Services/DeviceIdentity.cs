namespace KiryanaPOS.Desktop.Services;

/// <summary>
/// Remembers the locally enrolled device id in per-user application data. The id is sent as
/// X-Device-Registration-Id so sales and held bills made on this PC are attributed to the device.
/// </summary>
public static class DeviceIdentity
{
    private static readonly object Sync = new();
    private static bool _loaded;
    private static Guid? _currentDeviceRegistrationId;

    public static Guid? CurrentDeviceRegistrationId
    {
        get
        {
            EnsureLoaded();
            lock (Sync)
            {
                return _currentDeviceRegistrationId;
            }
        }
    }

    public static void SetCurrent(Guid deviceRegistrationId)
    {
        lock (Sync)
        {
            _loaded = true;
            _currentDeviceRegistrationId = deviceRegistrationId;
            TryWrite(deviceRegistrationId.ToString("D"));
        }
    }

    public static void Clear()
    {
        lock (Sync)
        {
            _loaded = true;
            _currentDeviceRegistrationId = null;
            TryWrite(string.Empty);
        }
    }

    public static string MachineDeviceCode()
    {
        var cleaned = new string((Environment.MachineName ?? string.Empty)
            .ToUpperInvariant()
            .Where(character => char.IsLetterOrDigit(character) || character is '-' or '_')
            .Take(32)
            .ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? "DESKTOP" : cleaned;
    }

    private static void EnsureLoaded()
    {
        lock (Sync)
        {
            if (_loaded)
            {
                return;
            }

            _loaded = true;
            try
            {
                var path = GetPath();
                if (File.Exists(path))
                {
                    var text = File.ReadAllText(path).Trim();
                    if (Guid.TryParse(text, out var stored))
                    {
                        _currentDeviceRegistrationId = stored;
                    }
                }
            }
            catch (IOException)
            {
                _currentDeviceRegistrationId = null;
            }
            catch (UnauthorizedAccessException)
            {
                _currentDeviceRegistrationId = null;
            }
        }
    }

    private static void TryWrite(string value)
    {
        try
        {
            var path = GetPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, value);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string GetPath() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KiryanaPOS",
            "device-registration.txt");
}

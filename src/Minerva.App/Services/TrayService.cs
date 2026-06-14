using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using Minerva.Core.DTOs;
using SD = System.Drawing;

namespace Minerva.App.Services;

public sealed class TrayService : ITrayService, IDisposable
{
    private readonly AppSettings _settings;
    private TaskbarIcon? _tray;

    private static readonly Color Grey  = Color.FromRgb(107, 114, 128);
    private static readonly Color Amber = Color.FromRgb(245, 158, 11);
    private static readonly Color Red   = Color.FromRgb(231, 76, 60);

    // Cached .ico file paths (grey/amber/red), written once on first use
    private static readonly string TempDir =
        Path.Combine(Path.GetTempPath(), "Minerva", "Icons");

    public TrayService(AppSettings settings)
    {
        _settings = settings;
        Directory.CreateDirectory(TempDir);
    }

    public void Initialize()
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            _tray = new TaskbarIcon
            {
                ToolTipText = "Minerva — Goddess of a Thousand Works",
                IconSource = GetIcon(Grey),
                MenuActivation = PopupActivationMode.RightClick,
                NoLeftClickDelay = true,
                DoubleClickCommand = new RelayAction(RestoreWindow),
            };
            _tray.ForceCreate();

            var menu = new System.Windows.Controls.ContextMenu();
            var showItem = new System.Windows.Controls.MenuItem { Header = "Show Minerva" };
            showItem.Click += (_, _) => RestoreWindow();
            var exitItem = new System.Windows.Controls.MenuItem { Header = "Exit" };
            exitItem.Click += (_, _) => Application.Current.Shutdown();
            menu.Items.Add(showItem);
            menu.Items.Add(new System.Windows.Controls.Separator());
            menu.Items.Add(exitItem);
            _tray.ContextMenu = menu;
        });
    }

    public void SetHealthState(bool hasWarning, bool hasCritical)
    {
        if (_tray is null) return;
        Application.Current.Dispatcher.Invoke(() =>
        {
            var color = hasCritical ? Red : hasWarning ? Amber : Grey;
            _tray.IconSource = GetIcon(color);
        });
    }

    // Returns a BitmapImage with a valid file URI so H.NotifyIcon can read it.
    // Writes the .ico to a temp file on first use and caches the path.
    private static BitmapImage GetIcon(Color wpfColor)
    {
        var name = $"owl_{wpfColor.R:X2}{wpfColor.G:X2}{wpfColor.B:X2}.ico";
        var path = Path.Combine(TempDir, name);

        if (!File.Exists(path))
        {
            var sdColor = SD.Color.FromArgb(wpfColor.A, wpfColor.R, wpfColor.G, wpfColor.B);
            WriteIcoFile(sdColor, path);
        }

        var uri = new Uri(path, UriKind.Absolute);
        var bi = new BitmapImage(uri);
        bi.Freeze();
        return bi;
    }

    // Draws a 16×16 owl-eyes bitmap and saves it as a .ico file.
    private static void WriteIcoFile(SD.Color eyeColor, string path)
    {
        using var bmp = new SD.Bitmap(16, 16, SD.Imaging.PixelFormat.Format32bppArgb);
        using var g = SD.Graphics.FromImage(bmp);
        g.SmoothingMode = SD.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(SD.Color.Transparent);

        // Dark oval body
        using var bodyBrush = new SD.SolidBrush(SD.Color.FromArgb(220, 10, 14, 22));
        g.FillEllipse(bodyBrush, 0, 1, 16, 14);

        // Ear tufts
        SD.PointF[] leftEar  = [new(3, 3), new(1, 0), new(5, 3)];
        SD.PointF[] rightEar = [new(13, 3), new(15, 0), new(11, 3)];
        g.FillPolygon(bodyBrush, leftEar);
        g.FillPolygon(bodyBrush, rightEar);

        // Eyes
        using var eyeBrush = new SD.SolidBrush(eyeColor);
        g.FillEllipse(eyeBrush, 2, 5, 5, 5);
        g.FillEllipse(eyeBrush, 9, 5, 5, 5);

        // Pupils
        using var pupilBrush = new SD.SolidBrush(SD.Color.FromArgb(10, 12, 16));
        g.FillEllipse(pupilBrush, 3, 6, 3, 3);
        g.FillEllipse(pupilBrush, 10, 6, 3, 3);

        var hIcon = bmp.GetHicon();
        try
        {
            using var icon = SD.Icon.FromHandle(hIcon);
            using var fs = File.Create(path);
            icon.Save(fs);
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static void RestoreWindow()
    {
        var w = Application.Current.MainWindow;
        if (w is null) return;
        w.Show();
        w.WindowState = WindowState.Normal;
        w.Activate();
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public void Dispose() => _tray?.Dispose();

    private sealed class RelayAction(Action execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => execute();
    }
}

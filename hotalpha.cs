using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new HotAlphaApplicationContext());
    }
}

public class HotAlphaApplicationContext : ApplicationContext
{
    private NotifyIcon trayIcon;
    private ContextMenuStrip trayMenu;
    private Dictionary<IntPtr, byte> windowOpacities = new();
    private HiddenForm hiddenForm;

    private const int ID_INCREASE = 9001;
    private const int ID_DECREASE = 9002;
    private const int ID_RESET = 9003;
    private const int ID_EXIT = 9004;

    public HotAlphaApplicationContext()
    {
        hiddenForm = new HiddenForm(this);

        // Create Tray Icon & Menu
        trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("HotAlpha - Window Transparency", null, (s, e) => { }).Enabled = false;
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Ctrl + Alt + PageUp: Increase Opacity (+5%)", null, (s, e) => { }).Enabled = false;
        trayMenu.Items.Add("Ctrl + Alt + PageDown: Decrease Opacity (-5%)", null, (s, e) => { }).Enabled = false;
        trayMenu.Items.Add("Ctrl + Alt + Home: Reset Opacity (100%)", null, (s, e) => { }).Enabled = false;
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Exit", null, Exit);

        trayIcon = new NotifyIcon()
        {
            Icon = SystemIcons.Application,
            ContextMenuStrip = trayMenu,
            Visible = true,
            Text = "HotAlpha (Ctrl+Alt+PgUp/PgDn)"
        };

        RegisterHotKeys();
    }

    private void RegisterHotKeys()
    {
        IntPtr hwnd = hiddenForm.Handle;
        Win32.RegisterHotKey(hwnd, ID_INCREASE, Win32.MOD_CONTROL | Win32.MOD_ALT | Win32.MOD_NOREPEAT, (uint)Keys.PageUp);
        Win32.RegisterHotKey(hwnd, ID_DECREASE, Win32.MOD_CONTROL | Win32.MOD_ALT | Win32.MOD_NOREPEAT, (uint)Keys.PageDown);
        Win32.RegisterHotKey(hwnd, ID_RESET, Win32.MOD_CONTROL | Win32.MOD_ALT | Win32.MOD_NOREPEAT, (uint)Keys.Home);
    }

    private void UnregisterHotKeys()
    {
        IntPtr hwnd = hiddenForm.Handle;
        Win32.UnregisterHotKey(hwnd, ID_INCREASE);
        Win32.UnregisterHotKey(hwnd, ID_DECREASE);
        Win32.UnregisterHotKey(hwnd, ID_RESET);
    }

    public void HandleHotkey(int id)
    {
        if (id == ID_INCREASE) AdjustOpacity(5);
        else if (id == ID_DECREASE) AdjustOpacity(-5);
        else if (id == ID_RESET) AdjustOpacity(100, true);
    }

    private void AdjustOpacity(int percentChange, bool absolute = false)
    {
        IntPtr hwnd = Win32.GetForegroundWindow();
        if (hwnd == IntPtr.Zero || hwnd == hiddenForm.Handle) return;

        // Don't modify desktop or shell windows
        if (IsShellWindow(hwnd)) return;

        int exStyle = Win32.GetWindowLong(hwnd, Win32.GWL_EXSTYLE);
        if ((exStyle & Win32.WS_EX_LAYERED) == 0)
        {
            Win32.SetWindowLong(hwnd, Win32.GWL_EXSTYLE, exStyle | Win32.WS_EX_LAYERED);
        }

        if (!windowOpacities.TryGetValue(hwnd, out byte currentAlpha))
        {
            currentAlpha = 255;
        }

        int newAlpha;
        if (absolute)
        {
            newAlpha = (percentChange * 255) / 100;
        }
        else
        {
            int delta = (percentChange * 255) / 100;
            newAlpha = currentAlpha + delta;
        }

        newAlpha = Math.Clamp(newAlpha, 25, 255); // Minimum ~10% opacity
        byte finalAlpha = (byte)newAlpha;

        windowOpacities[hwnd] = finalAlpha;
        Win32.SetLayeredWindowAttributes(hwnd, 0, finalAlpha, Win32.LWA_ALPHA);
    }

    private bool IsShellWindow(IntPtr hwnd)
    {
        IntPtr shellWindow = Win32.GetShellWindow();
        if (hwnd == shellWindow) return true;
        
        // Check class name for desktop/taskbar
        var className = new System.Text.StringBuilder(256);
        Win32.GetClassName(hwnd, className, className.Capacity);
        string name = className.ToString();
        if (name == "Progman" || name == "WorkerW" || name == "Shell_TrayWnd") return true;

        return false;
    }

    private void Exit(object? sender, EventArgs e)
    {
        UnregisterHotKeys();
        trayIcon.Visible = false;
        trayIcon.Dispose();
        Application.Exit();
    }
}

public class HiddenForm : Form
{
    private HotAlphaApplicationContext context;

    public HiddenForm(HotAlphaApplicationContext context)
    {
        this.context = context;
        this.ShowInTaskbar = false;
        this.WindowState = FormWindowState.Minimized;
        this.Load += (s, e) => { this.Hide(); };
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312) // WM_HOTKEY
        {
            context.HandleHotkey(m.WParam.ToInt32());
        }
        base.WndProc(ref m);
    }
}

public static class Win32
{
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern IntPtr GetShellWindow();

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll")]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_LAYERED = 0x80000;
    public const uint LWA_ALPHA = 0x2;

    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_WIN = 0x0008;
    public const uint MOD_NOREPEAT = 0x4000;
}

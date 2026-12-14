using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Speech.Synthesis;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Speak Selection Tray Utility")]
[assembly: AssemblyDescription("Reads highlighted text aloud using Windows Speech Synthesis.")]
[assembly: AssemblyCompany("Local User Utility")]
[assembly: AssemblyProduct("SpeakSelection")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace SpeakSelectionTray
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "SpeakSelectionTraySingleInstanceMutex", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("Speak Selection is already running in your system tray.",
                        "Speak Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayAppContext());
            }
        }
    }

    public class TrayAppContext : ApplicationContext
    {
        private NotifyIcon trayIcon;
        private HotkeyWindow hotkeyWindow;
        private SpeechSynthesizer synth;
        private ToastBanner banner;
        private IntPtr lastActiveWindow = IntPtr.Zero;

        // Settings stored in User Registry
        private const string REG_KEY = @"Software\LocalUserUtility\SpeakSelection";
        private string selectedVoice = "";
        private int speechRate = 0; // -10 to 10

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        public TrayAppContext()
        {
            synth = new SpeechSynthesizer();
            LoadSettings();

            banner = new ToastBanner(() => StopReading());

            Icon appIcon = GenerateAppIcon();

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Read Selected Text (Ctrl+Shift+S)", null, (s, e) => TriggerReadFromMenu());
            menu.Items.Add("Stop Reading", null, (s, e) => StopReading());
            menu.Items.Add(new ToolStripSeparator());

            // Voice Submenu
            ToolStripMenuItem voiceMenu = new ToolStripMenuItem("Voices");
            PopulateVoiceMenu(voiceMenu);
            menu.Items.Add(voiceMenu);

            // Speed Submenu
            ToolStripMenuItem speedMenu = new ToolStripMenuItem("Reading Speed");
            PopulateSpeedMenu(speedMenu);
            menu.Items.Add(speedMenu);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, (s, e) => ExitApp());

            menu.Opening += (s, e) =>
            {
                IntPtr current = GetForegroundWindow();
                if (current != IntPtr.Zero) lastActiveWindow = current;
            };

            trayIcon = new NotifyIcon
            {
                Icon = appIcon,
                Text = "Speak Selection (Ctrl+Shift+S)",
                ContextMenuStrip = menu,
                Visible = true
            };

            trayIcon.DoubleClick += (s, e) => TriggerReadFromMenu();

            hotkeyWindow = new HotkeyWindow();
            hotkeyWindow.HotkeyPressed += (s, e) => ReadSelection(false);
            if (!hotkeyWindow.RegisterCtrlShiftS())
            {
                trayIcon.ShowBalloonTip(3000, "Speak Selection",
                    "Ctrl+Shift+S is in use. Use right-click menu instead.",
                    ToolTipIcon.Warning);
            }
        }

        private void LoadSettings()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(REG_KEY))
                {
                    if (key != null)
                    {
                        selectedVoice = key.GetValue("Voice", "").ToString();
                        speechRate = Convert.ToInt32(key.GetValue("Rate", 0));
                    }
                }
            }
            catch { }
        }

        private void SaveSettings()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(REG_KEY))
                {
                    key.SetValue("Voice", selectedVoice);
                    key.SetValue("Rate", speechRate);
                }
            }
            catch { }
        }

private void PopulateVoiceMenu(ToolStripMenuItem parent)
        {
            parent.DropDownItems.Clear();
            var installedVoices = synth.GetInstalledVoices();

            foreach (var voice in installedVoices)
            {
                if (!voice.Enabled) continue;
                string vName = voice.VoiceInfo.Name;

                // Skip older SAPI5 "Desktop" duplicates when OneCore versions exist
                if (vName.EndsWith(" Desktop")) continue;

                string displayName = vName.Replace("Microsoft ", "");

                ToolStripMenuItem item = new ToolStripMenuItem(displayName);
                item.Tag = vName;
                item.Checked = (vName == selectedVoice || (string.IsNullOrEmpty(selectedVoice) && voice.VoiceInfo.Id == synth.Voice.Id));

                item.Click += (s, e) =>
                {
                    selectedVoice = vName;
                    SaveSettings();
                    foreach (ToolStripMenuItem i in parent.DropDownItems) i.Checked = false;
                    item.Checked = true;

                    // Speak a quick preview using the newly selected voice
                    StopReading();
                    synth.SelectVoice(vName);
                    synth.Rate = speechRate;
                    synth.SpeakAsync("Voice changed to " + displayName);
                };

                parent.DropDownItems.Add(item);
            }
        }

        private void PopulateSpeedMenu(ToolStripMenuItem parent)
        {
            parent.DropDownItems.Clear();
            int[] rates = { -4, -2, 0, 1, 2, 3, 5 };
            string[] labels = { "Very Slow (-4)", "Slow (-2)", "Normal (0)", "Fast (+1)", "Faster (+2)", "Very Fast (+3)", "Super Fast (+5)" };

            for (int i = 0; i < rates.Length; i++)
            {
                int r = rates[i];
                ToolStripMenuItem item = new ToolStripMenuItem(labels[i]);
                item.Tag = r;
                item.Checked = (speechRate == r);

                item.Click += (s, e) =>
                {
                    speechRate = r;
                    SaveSettings();
                    foreach (ToolStripMenuItem iItem in parent.DropDownItems) iItem.Checked = false;
                    item.Checked = true;
                };

                parent.DropDownItems.Add(item);
            }
        }

        private void TriggerReadFromMenu()
        {
            if (lastActiveWindow != IntPtr.Zero)
            {
                SetForegroundWindow(lastActiveWindow);
                Thread.Sleep(80);
            }
            ReadSelection(true);
        }

        private void ReadSelection(bool fromMenu)
        {
            StopReading();

            try
            {
                Clipboard.Clear();
                Thread.Sleep(50);
                if (!fromMenu)
                {
                    SendKeys.SendWait("^+");
                    Thread.Sleep(40);
                }
                SendKeys.SendWait("^c");
                Thread.Sleep(150);

                string text = "";
                for (int i = 0; i < 6; i++)
                {
                    if (Clipboard.ContainsText())
                    {
                        text = Clipboard.GetText();
                        if (!string.IsNullOrWhiteSpace(text)) break;
                    }
                    Thread.Sleep(40);
                }

                if (!string.IsNullOrWhiteSpace(text))
                {
                    banner.ShowReading();
                    synth.SpeakCompleted -= Synth_SpeakCompleted;
                    synth.SpeakCompleted += Synth_SpeakCompleted;

                    // Apply settings
                    try
                    {
                        if (!string.IsNullOrEmpty(selectedVoice))
                            synth.SelectVoice(selectedVoice);
                    }
                    catch { }

                    synth.Rate = speechRate;
                    synth.SpeakAsync(text);
                }
                else
                {
                    banner.ShowEmpty();
                    Console.Beep(500, 150);
                }
            }
            catch
            {
                banner.ShowEmpty();
                Console.Beep(500, 150);
            }
        }

        private void Synth_SpeakCompleted(object sender, SpeakCompletedEventArgs e)
        {
            if (banner.InvokeRequired)
                banner.BeginInvoke(new Action(() => banner.HideBanner()));
            else
                banner.HideBanner();
        }

        private void StopReading()
        {
            try { synth.SpeakAsyncCancelAll(); } catch { }
            banner.HideBanner();
        }

        private void ExitApp()
        {
            StopReading();
            hotkeyWindow.Dispose();
            trayIcon.Visible = false;
            trayIcon.Dispose();
            synth.Dispose();
            Application.Exit();
        }

        private Icon GenerateAppIcon()
        {
            // Vector-draws the requested head + speech bubble icon at 32x32
            Bitmap bmp = new Bitmap(32, 32);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                // Head silhouette (cobalt & cyan)
                using (var brush = new System.Drawing.Drawing2D.LinearGradientBrush(
                    new Rectangle(0, 0, 32, 32), Color.FromArgb(0, 120, 215), Color.FromArgb(0, 195, 255), 45f))
                {
                    // Head shape
                    g.FillEllipse(brush, 2, 4, 18, 19);
                    g.FillEllipse(brush, 6, 12, 14, 14);
                    // Jaw / Neck
                    PointF[] neck = {
                        new PointF(3, 16),
                        new PointF(18, 17),
                        new PointF(15, 27),
                        new PointF(5, 26)
                    };
                    g.FillPolygon(brush, neck);
                    // Nose / Mouth profile
                    PointF[] face = {
                        new PointF(16, 7),
                        new PointF(22, 12), // nose
                        new PointF(19, 14), // bridge
                        new PointF(21, 16), // upper lip
                        new PointF(18, 18), // mouth
                        new PointF(20, 21), // chin
                        new PointF(15, 23)
                    };
                    g.FillPolygon(brush, face);
                }

                // Speech box (bright cyan)
                using (var bubbleBrush = new SolidBrush(Color.FromArgb(0, 210, 255)))
                {
                    g.FillRoundRectangle(bubbleBrush, 21, 11, 11, 9, 2);
                    // Speech tail
                    Point[] tail = {
                        new Point(21, 15),
                        new Point(18, 15),
                        new Point(21, 17)
                    };
                    g.FillPolygon(bubbleBrush, tail);
                }

                // Wave/text lines in bubble
                using (Pen linePen = new Pen(Color.FromArgb(32, 32, 32), 1f))
                {
                    g.DrawLine(linePen, 23, 14, 29, 14);
                    g.DrawLine(linePen, 23, 16, 28, 16);
                }
            }
            IntPtr hIcon = bmp.GetHicon();
            return Icon.FromHandle(hIcon);
        }
    }

    public static class GraphicsExtensions
    {
        public static void FillRoundRectangle(this Graphics g, Brush brush, float x, float y, float width, float height, float radius)
        {
            using (var path = new System.Drawing.Drawing2D.GraphicsPath())
            {
                path.AddArc(x, y, radius * 2, radius * 2, 180, 90);
                path.AddArc(x + width - radius * 2, y, radius * 2, radius * 2, 270, 90);
                path.AddArc(x + width - radius * 2, y + height - radius * 2, radius * 2, radius * 2, 0, 90);
                path.AddArc(x, y + height - radius * 2, radius * 2, radius * 2, 90, 90);
                path.CloseAllFigures();
                g.FillPath(brush, path);
            }
        }
    }

    public class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 9001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_NOREPEAT = 0x4000;
        private const uint VK_S = 0x53;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public event EventHandler HotkeyPressed;

        public HotkeyWindow()
        {
            CreateHandle(new CreateParams());
        }

        public bool RegisterCtrlShiftS()
        {
            return RegisterHotKey(this.Handle, HOTKEY_ID, MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, VK_S);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                if (HotkeyPressed != null) HotkeyPressed(this, EventArgs.Empty);
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            UnregisterHotKey(this.Handle, HOTKEY_ID);
            DestroyHandle();
        }
    }

    public class ToastBanner : Form
    {
        private Label label;
        private Button stopBtn;
        private System.Windows.Forms.Timer hideTimer;

        protected override bool ShowWithoutActivation { get { return true; } }

        public ToastBanner(Action onStop)
        {
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(275, 48);
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(32, 32, 32);
            TopMost = true;
            ShowInTaskbar = false;

            label = new Label
            {
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Location = new Point(12, 0),
                Size = new Size(175, 48),
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(label);

            stopBtn = new Button
            {
                Text = "Stop",
                BackColor = Color.FromArgb(200, 50, 50),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Size = new Size(68, 30),
                Location = new Point(195, 9),
                Cursor = Cursors.Hand
            };
            stopBtn.FlatAppearance.BorderSize = 0;
            stopBtn.Click += (s, e) => { if (onStop != null) onStop(); };
            Controls.Add(stopBtn);

            hideTimer = new System.Windows.Forms.Timer { Interval = 900 };
            hideTimer.Tick += (s, e) =>
            {
                hideTimer.Stop();
                Hide();
            };
        }

        private void PositionBottomRight()
        {
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(screen.Right - 295, screen.Bottom - 68);
        }

        public void ShowReading()
        {
            hideTimer.Stop();
            PositionBottomRight();
            label.Size = new Size(175, 48);
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Text = "Reading selection...";
            stopBtn.Visible = true;
            if (!Visible) Show();
        }

        public void ShowEmpty()
        {
            hideTimer.Stop();
            PositionBottomRight();
            stopBtn.Visible = false;
            label.Size = new Size(251, 48);
            label.TextAlign = ContentAlignment.MiddleCenter;
            label.Text = "No text selected";
            if (!Visible) Show();
            hideTimer.Start();
        }

        public void HideBanner()
        {
            hideTimer.Stop();
            if (Visible) Hide();
        }
    }
}
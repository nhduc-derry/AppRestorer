using System;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Threading.Tasks;

namespace AppRestorer
{
    public partial class Form1 : Form
    {
        NotifyIcon tray;
        ContextMenuStrip menu;

        string StatePath =>
            System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "screens.json"
            );

        public Form1()
        {
            InitializeComponent();

            InitTray();
            RegisterStartup();

            this.ShowInTaskbar = false;
            this.WindowState = FormWindowState.Minimized;
            this.Visible = false;

            SystemEvents.SessionEnding += OnSessionEnding;
        }

        void InitTray() 
        {
            menu = new ContextMenuStrip();
            menu.Items.Add("Restore windows", null, (_, __) => RestoreNow());
            menu.Items.Add("Save windows", null, (_, __) => SaveNow());
            menu.Items.Add("-");
            menu.Items.Add("Exit", null, (_, __) => ExitApp());

            tray = new NotifyIcon
            {
                Icon = this.Icon,
                Text = "AppRestorer",
                ContextMenuStrip = menu,
                Visible = true
            };

            tray.DoubleClick += (_, __) => RestoreNow();
        }
        void RegisterStartup() 
        {
            try
            {
                var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Run", true);

                if (key == null) return;

                key.SetValue("AppRestorer", Application.ExecutablePath);
                key.Close();
            }
            catch { }
        }

        // ================= LIFECYCLE =================
        protected override async void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            this.Hide(); // không hiện UI

            await Task.Delay(5000); // đợi desktop load
            RestoreNow();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide();
            }
        }

        void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            SaveNow();
        }

        void SaveNow() 
        {
            try
            {
                WindowService.Save(StatePath);
                tray.ShowBalloonTip(1000, "AppRestorer", "Windows saved", ToolTipIcon.Info);
            }
            catch { }
        }
        void RestoreNow() 
        {
            try
            {
                WindowService.Restore(StatePath);
                tray.ShowBalloonTip(1000, "AppRestorer", "Windows restored", ToolTipIcon.Info);
            }
            catch { }
        }

        void ExitApp() 
        {
            SaveNow();
            tray.Visible = false;
            Application.Exit();
        }
    }
}

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("日迹 · 每日工作日志 安装程序")]
[assembly: AssemblyDescription("日迹 · 每日工作日志 v1.2.0 Windows 安装包 - Developed by Neo King")]
[assembly: AssemblyCompany("Neo King")]
[assembly: AssemblyProduct("日迹 · 每日工作日志")]
[assembly: AssemblyCopyright("Copyright © Neo King")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace NeoKingWorkLogSetup
{
    internal static class Program
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Support optional silent install for automated testing: --silent --dir="..." --no-launch
            if (args != null && args.Any(a => string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase)))
            {
                string dir = InstallerCore.GetDefaultInstallDir();
                bool launch = true;
                bool desktopLnk = false;
                bool startMenu = false;
                bool autoStart = false;
                foreach (var a in args)
                {
                    if (a.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase))
                        dir = a.Substring(6).Trim('"');
                    else if (string.Equals(a, "--no-launch", StringComparison.OrdinalIgnoreCase))
                        launch = false;
                    else if (string.Equals(a, "--shortcuts", StringComparison.OrdinalIgnoreCase))
                    { desktopLnk = true; startMenu = true; }
                }
                InstallerCore.Install(dir, desktopLnk, startMenu, autoStart, false);
                if (launch)
                {
                    Process.Start(Path.Combine(dir, InstallerCore.AppExeName));
                }
                return;
            }

            Application.Run(new SetupForm());
        }
    }

    internal static class InstallerCore
    {
        public const string AppDisplayName = "日迹 · 每日工作日志";
        public const string AppShortName = "日迹工作日志";
        public const string AppExeName = "日迹工作日志.exe";
        public const string AppVersion = "1.2.0";
        public const string Publisher = "Neo King";
        public const string RegUninstallPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\NeoKingWorkLog";
        public const string RegRunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string RegRunName = "NeoKingWorkLog";

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        public static string GetDefaultInstallDir()
        {
            // Check if already installed (preserve previous install dir for smooth upgrades!)
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RegUninstallPath, false))
                {
                    if (key != null)
                    {
                        var existing = key.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrWhiteSpace(existing)) return existing;
                    }
                }
            }
            catch { }

            // Prefer D:\NeoKing\日迹工作日志 if D:\ is a writable fixed drive; otherwise %LocalAppData%\NeoKing\日迹工作日志
            try
            {
                var dDrive = DriveInfo.GetDrives().FirstOrDefault(d => d.Name.Equals("D:\\", StringComparison.OrdinalIgnoreCase) && d.IsReady && d.DriveType == DriveType.Fixed);
                if (dDrive != null)
                {
                    string candidate = @"D:\NeoKing\日迹工作日志";
                    return candidate;
                }
            }
            catch { }

            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NeoKing",
                "日迹工作日志"
            );
        }

        public static void Install(string installDir, bool createDesktopShortcut, bool createStartMenu, bool enableAutoStart, bool registerUninstall = true)
        {
            if (string.IsNullOrWhiteSpace(installDir))
                throw new ArgumentException("安装目录不能为空。");

            Directory.CreateDirectory(installDir);
            string dataDir = Path.Combine(installDir, "data");
            string backupDir = Path.Combine(installDir, "backups");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(backupDir);

            // Gracefully stop running app before overwriting exe (data & backups are NEVER touched)
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(AppExeName)))
            {
                try
                {
                    p.Kill();
                    p.WaitForExit(3000);
                }
                catch { }
            }
            Thread.Sleep(200);

            string targetExe = Path.Combine(installDir, AppExeName);
            var asm = Assembly.GetExecutingAssembly();
            using (var stream = asm.GetManifestResourceStream("app_payload.exe"))
            {
                if (stream == null) throw new FileNotFoundException("安装包内部程序资源缺失。");
                using (var fs = new FileStream(targetExe, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.CopyTo(fs);
                }
            }

            // Create Desktop shortcut
            if (createDesktopShortcut)
            {
                string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                CreateShortcut(
                    Path.Combine(desktopDir, AppShortName + ".lnk"),
                    targetExe,
                    "",
                    installDir,
                    AppDisplayName + " - Developed by " + Publisher
                );
            }

            // Create Start Menu shortcuts (Launch + Uninstall)
            if (createStartMenu)
            {
                string programsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppShortName);
                Directory.CreateDirectory(programsDir);
                CreateShortcut(
                    Path.Combine(programsDir, AppShortName + ".lnk"),
                    targetExe,
                    "",
                    installDir,
                    AppDisplayName + " - Developed by " + Publisher
                );
                CreateShortcut(
                    Path.Combine(programsDir, "卸载 " + AppShortName + ".lnk"),
                    targetExe,
                    "--uninstall",
                    installDir,
                    "卸载 " + AppDisplayName
                );
            }

            // Auto-start registry entry
            try
            {
                using (var runKey = Registry.CurrentUser.OpenSubKey(RegRunPath, true))
                {
                    if (runKey != null)
                    {
                        if (enableAutoStart)
                            runKey.SetValue(RegRunName, "\"" + targetExe + "\" --minimized");
                        else
                            runKey.DeleteValue(RegRunName, false);
                    }
                }
            }
            catch { }

            // Register in Windows "Apps & Features / Uninstall Programs" (Current User, no Admin UAC required!)
            if (registerUninstall)
            {
                try
                {
                    using (var key = Registry.CurrentUser.CreateSubKey(RegUninstallPath))
                    {
                        if (key != null)
                        {
                            key.SetValue("DisplayName", AppDisplayName);
                            key.SetValue("DisplayVersion", AppVersion);
                            key.SetValue("Publisher", Publisher);
                            key.SetValue("InstallLocation", installDir);
                            key.SetValue("DisplayIcon", targetExe + ",0");
                            key.SetValue("UninstallString", "\"" + targetExe + "\" --uninstall");
                            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                            key.SetValue("EstimatedSize", (int)(new FileInfo(targetExe).Length / 1024) + 512, RegistryValueKind.DWord);
                        }
                    }
                }
                catch { }
            }
            // Notify Windows Explorer to refresh shortcut & file icons immediately
            try { SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero); } catch { }
        }

        private static void CreateShortcut(string lnkPath, string targetPath, string arguments, string workingDir, string description)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            try
            {
                object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments ?? "" });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath + ",0" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            finally
            {
                try { Marshal.FinalReleaseComObject(shell); } catch { }
            }
        }
    }

    internal sealed class SetupForm : Form
    {
        private TextBox _txtDir;
        private CheckBox _chkDesktop;
        private CheckBox _chkStartMenu;
        private CheckBox _chkAutoStart;
        private CheckBox _chkLaunchNow;
        private Button _btnBrowse;
        private Button _btnInstall;
        private Button _btnCancel;
        private Label _lblStatus;
        private ProgressBar _progress;
        private bool _installed = false;
        private string _installedExe = "";

        public SetupForm()
        {
            Text = "安装向导 · 日迹 每日工作日志 v1.2.0";
            ClientSize = new Size(572, 444);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(246, 248, 252);
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);

            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildUi();
        }

        private Image LoadEmbeddedImage(string resourceName)
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (var s = asm.GetManifestResourceStream(resourceName))
                {
                    if (s != null)
                    {
                        using (var img = Image.FromStream(s))
                        {
                            return new Bitmap(img);
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private void BuildUi()
        {
            // Modern Gradient Header Banner matching the new 日迹 App Icon
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 104,
                Padding = new Padding(24, 18, 24, 16)
            };
            header.Paint += (s, e) =>
            {
                using (var brush = new LinearGradientBrush(
                    new Rectangle(0, 0, header.Width, header.Height),
                    Color.FromArgb(37, 99, 235),
                    Color.FromArgb(67, 56, 202),
                    LinearGradientMode.Horizontal))
                {
                    e.Graphics.FillRectangle(brush, header.ClientRectangle);
                }
            };

            var pic = new PictureBox
            {
                Location = new Point(24, 20),
                Size = new Size(64, 64),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Image = LoadEmbeddedImage("app_icon.png")
            };
            var lblTitle = new Label
            {
                Text = "日迹 · 每日工作日志",
                Font = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(102, 22)
            };
            var lblSub = new Label
            {
                Text = "版本 v1.2.0   |   纯本地离线 · 自动存盘与每日快照备份",
                Font = new Font("Microsoft YaHei UI", 9f),
                ForeColor = Color.FromArgb(219, 234, 254),
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(104, 56)
            };
            header.Controls.Add(pic);
            header.Controls.Add(lblTitle);
            header.Controls.Add(lblSub);
            Controls.Add(header);

            // Body
            int y = 122;
            var lblDir = new Label
            {
                Text = "安装目录（程序、日志数据 data 与自动备份 backups 将集中保存在此文件夹内）：",
                Location = new Point(24, y),
                Size = new Size(524, 22),
                ForeColor = Color.FromArgb(55, 65, 81)
            };
            Controls.Add(lblDir);
            y += 26;

            _txtDir = new TextBox
            {
                Location = new Point(24, y),
                Size = new Size(428, 28),
                Text = InstallerCore.GetDefaultInstallDir()
            };
            _btnBrowse = new Button
            {
                Text = "浏览...",
                Location = new Point(460, y - 1),
                Size = new Size(88, 28),
                FlatStyle = FlatStyle.System
            };
            _btnBrowse.Click += BtnBrowse_Click;
            Controls.Add(_txtDir);
            Controls.Add(_btnBrowse);
            y += 42;

            // Options Box
            var optBox = new GroupBox
            {
                Text = "安装选项（桌面上只会生成一个干净的快捷方式，不散落数据文件夹）",
                Location = new Point(24, y),
                Size = new Size(524, 136),
                ForeColor = Color.FromArgb(55, 65, 81)
            };

            _chkDesktop = new CheckBox
            {
                Text = "创建桌面快捷方式（推荐）",
                Location = new Point(16, 26),
                AutoSize = true,
                Checked = true
            };
            _chkStartMenu = new CheckBox
            {
                Text = "添加到开始菜单（含标准卸载入口，卸载时默认保留日志数据）",
                Location = new Point(16, 54),
                AutoSize = true,
                Checked = true
            };
            _chkAutoStart = new CheckBox
            {
                Text = "开机自动启动（常驻右下角托盘，按 Alt+J 随时秒开）",
                Location = new Point(16, 82),
                AutoSize = true,
                Checked = false
            };
            _chkLaunchNow = new CheckBox
            {
                Text = "安装完成后立即打开「日迹 · 每日工作日志」",
                Location = new Point(16, 108),
                AutoSize = true,
                Checked = true
            };

            optBox.Controls.Add(_chkDesktop);
            optBox.Controls.Add(_chkStartMenu);
            optBox.Controls.Add(_chkAutoStart);
            optBox.Controls.Add(_chkLaunchNow);
            Controls.Add(optBox);
            y += 148;

            _progress = new ProgressBar
            {
                Location = new Point(24, y),
                Size = new Size(524, 12),
                Style = ProgressBarStyle.Continuous,
                Value = 0
            };
            Controls.Add(_progress);
            y += 18;

            _lblStatus = new Label
            {
                Text = "无需管理员权限 · 覆盖安装会自动保留你原有的历史日志与备份",
                Location = new Point(24, y),
                Size = new Size(524, 22),
                Font = new Font("Microsoft YaHei UI", 8.5f),
                ForeColor = Color.FromArgb(107, 114, 128)
            };
            Controls.Add(_lblStatus);

            // Footer Bar
            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = Color.White
            };
            footer.Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(229, 231, 235)))
                    e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };

            var picDev = new PictureBox
            {
                Location = new Point(24, 16),
                Size = new Size(28, 28),
                SizeMode = PictureBoxSizeMode.Zoom,
                Image = LoadEmbeddedImage("neoking_logo.png")
            };
            var lblBrandFoot = new Label
            {
                Text = "开发人：Neo King",
                Location = new Point(58, 22),
                AutoSize = true,
                Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(75, 85, 99)
            };

            _btnCancel = new Button
            {
                Text = "取消",
                Location = new Point(354, 14),
                Size = new Size(88, 32),
                FlatStyle = FlatStyle.System
            };
            _btnCancel.Click += (s, e) => Close();

            _btnInstall = new Button
            {
                Text = "立即安装",
                Location = new Point(450, 14),
                Size = new Size(98, 32),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnInstall.FlatAppearance.BorderSize = 0;
            _btnInstall.Click += BtnInstall_Click;

            footer.Controls.Add(picDev);
            footer.Controls.Add(lblBrandFoot);
            footer.Controls.Add(_btnCancel);
            footer.Controls.Add(_btnInstall);
            Controls.Add(footer);
            AcceptButton = _btnInstall;
        }

        private void BtnBrowse_Click(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "选择「日迹 · 每日工作日志」的安装文件夹";
                dlg.SelectedPath = _txtDir.Text;
                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                {
                    string picked = dlg.SelectedPath.TrimEnd('\\');
                    // Auto-append subfolder if user picks a drive root or Desktop/Downloads directly
                    string folderName = Path.GetFileName(picked);
                    if (string.IsNullOrEmpty(folderName) ||
                        !folderName.Contains("日迹") && !folderName.ToLowerInvariant().Contains("worklog"))
                    {
                        picked = Path.Combine(picked, "日迹工作日志");
                    }
                    _txtDir.Text = picked;
                }
            }
        }

        private void BtnInstall_Click(object sender, EventArgs e)
        {
            if (_installed)
            {
                if (_chkLaunchNow.Checked && File.Exists(_installedExe))
                {
                    try { Process.Start(new ProcessStartInfo(_installedExe) { WorkingDirectory = Path.GetDirectoryName(_installedExe) }); } catch { }
                }
                Close();
                return;
            }

            string dir = (_txtDir.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(dir))
            {
                MessageBox.Show("请先选择安装目录。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Prevent accidentally installing directly onto Desktop root
            try
            {
                string norm = Path.GetFullPath(dir).TrimEnd('\\').ToLowerInvariant();
                string desktop = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)).TrimEnd('\\').ToLowerInvariant();
                if (norm == desktop)
                {
                    dir = Path.Combine(dir, "日迹工作日志");
                    _txtDir.Text = dir;
                }
            }
            catch { }

            _btnInstall.Enabled = false;
            _btnBrowse.Enabled = false;
            _txtDir.Enabled = false;
            _progress.Value = 30;
            _lblStatus.Text = "正在安装主程序与创建快捷方式...";
            Application.DoEvents();

            try
            {
                InstallerCore.Install(
                    dir,
                    _chkDesktop.Checked,
                    _chkStartMenu.Checked,
                    _chkAutoStart.Checked,
                    true
                );

                _progress.Value = 100;
                _installed = true;
                _installedExe = Path.Combine(dir, InstallerCore.AppExeName);
                _lblStatus.ForeColor = Color.FromArgb(4, 120, 87);
                _lblStatus.Text = "✔ 安装成功！数据与备份统一存放在：" + dir;
                _btnInstall.Text = _chkLaunchNow.Checked ? "完成并启动" : "完成";
                _btnInstall.BackColor = Color.FromArgb(16, 185, 129);
                _btnInstall.Enabled = true;
                _btnCancel.Visible = false;
            }
            catch (Exception ex)
            {
                _progress.Value = 0;
                _btnInstall.Enabled = true;
                _btnBrowse.Enabled = true;
                _txtDir.Enabled = true;
                _lblStatus.ForeColor = Color.FromArgb(185, 28, 28);
                _lblStatus.Text = "安装失败：" + ex.Message;
                MessageBox.Show("安装过程中遇到错误：\n" + ex.Message + "\n\n建议更换一个有写入权限的目录（如 D:\\NeoKing\\日迹工作日志）重试。", "安装失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}

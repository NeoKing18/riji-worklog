using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("日迹 · 每日工作日志")]
[assembly: AssemblyDescription("纯本地轻量绿色版每日工作日志软件 - Developed by Neo King")]
[assembly: AssemblyCompany("Neo King")]
[assembly: AssemblyProduct("日迹 · 每日工作日志")]
[assembly: AssemblyCopyright("Copyright © Neo King")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace NeoKingWorkLog
{
    internal static class NativeMethods
    {
        public const int MOD_ALT = 0x0001;
        public const int VK_J = 0x4A;
        public const int WM_HOTKEY = 0x0312;
        public static readonly IntPtr HWND_BROADCAST = (IntPtr)0xFFFF;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetDllDirectory(string lpPathName);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, int vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern int RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();
    }

    internal static class Program
    {
        public static readonly int WM_WAKEUP = NativeMethods.RegisterWindowMessage("NeoKing_WorkLog_WakeUp_v1");
        private static string _runtimeDir;

        [STAThread]
        private static void Main(string[] args)
        {
            try { NativeMethods.SetProcessDPIAware(); } catch { }

            if (args != null && args.Any(a => string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase)))
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                RunUninstaller();
                return;
            }

            bool createdNew;
            using (var mutex = new Mutex(true, "Local\\NeoKing_WorkLog_Desktop_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, WM_WAKEUP, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                if (!BootstrapRuntime())
                {
                    MessageBox.Show("初始化桌面运行组件失败，请检查本地目录权限。", "日迹 · 工作日志", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                bool startMinimized = args != null && args.Any(a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));
                DesktopRunner.Run(startMinimized);
            }
        }

        private static void RunUninstaller()
        {
            var confirm = MessageBox.Show(
                "确定要卸载「日迹 · 每日工作日志」吗？",
                "卸载 · 日迹工作日志 (Neo King)",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );
            if (confirm != DialogResult.Yes) return;

            var keepRes = MessageBox.Show(
                "是否保留你的历史工作日志和自动备份文件（data 与 backups 文件夹）？\n\n• 点击「是」：保留所有日志数据（推荐）\n• 点击「否」：连同历史日志数据一起彻底删除",
                "保留数据确认",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button1
            );
            bool keepData = (keepRes == DialogResult.Yes);

            // Close any running instance other than self
            int selfPid = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Application.ExecutablePath)))
            {
                try { if (p.Id != selfPid) p.Kill(); } catch { }
            }

            // Remove shortcuts
            try
            {
                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "日迹工作日志.lnk");
                if (File.Exists(desktopLnk)) File.Delete(desktopLnk);
            }
            catch { }
            try
            {
                string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "日迹工作日志");
                if (Directory.Exists(startMenuDir)) Directory.Delete(startMenuDir, true);
            }
            catch { }

            // Remove AutoStart & Uninstall registry keys
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key != null) key.DeleteValue("NeoKingWorkLog", false);
                }
            }
            catch { }
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\NeoKingWorkLog", false);
            }
            catch { }

            string exePath = Application.ExecutablePath;
            string installDir = Path.GetDirectoryName(exePath);

            // Delete data/backups only if user explicitly chose NOT to keep data
            if (!keepData)
            {
                try
                {
                    string d = Path.Combine(installDir, "data");
                    string b = Path.Combine(installDir, "backups");
                    if (Directory.Exists(d)) Directory.Delete(d, true);
                    if (Directory.Exists(b)) Directory.Delete(b, true);
                }
                catch { }
            }

            // Schedule self-deletion after exit
            try
            {
                string cmdArgs = keepData
                    ? string.Format("/c ping 127.0.0.1 -n 2 >nul & del /f /q \"{0}\"", exePath)
                    : string.Format("/c ping 127.0.0.1 -n 2 >nul & del /f /q \"{0}\" & rmdir \"{1}\"", exePath, installDir);
                Process.Start(new ProcessStartInfo("cmd.exe", cmdArgs)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                });
            }
            catch { }

            MessageBox.Show(
                keepData
                    ? "已卸载「日迹 · 每日工作日志」。\n\n你的历史记录与备份已完好保留在：\n" + installDir
                    : "已彻底卸载「日迹 · 每日工作日志」并清理数据。",
                "卸载完成",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );
        }

        private static bool BootstrapRuntime()
        {
            try
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                _runtimeDir = Path.Combine(localApp, "NeoKingWorkLog", "runtime_1.0.2903.40");
                Directory.CreateDirectory(_runtimeDir);

                ExtractResource("Microsoft.Web.WebView2.Core.dll", Path.Combine(_runtimeDir, "Microsoft.Web.WebView2.Core.dll"));
                ExtractResource("Microsoft.Web.WebView2.WinForms.dll", Path.Combine(_runtimeDir, "Microsoft.Web.WebView2.WinForms.dll"));
                ExtractResource("WebView2Loader.dll", Path.Combine(_runtimeDir, "WebView2Loader.dll"));

                NativeMethods.SetDllDirectory(_runtimeDir);
                AppDomain.CurrentDomain.AssemblyResolve += (sender, ev) =>
                {
                    try
                    {
                        var name = new AssemblyName(ev.Name).Name + ".dll";
                        var candidate = Path.Combine(_runtimeDir, name);
                        if (File.Exists(candidate))
                            return Assembly.LoadFrom(candidate);
                    }
                    catch { }
                    return null;
                };
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void ExtractResource(string resourceName, string targetPath)
        {
            var asm = Assembly.GetExecutingAssembly();
            using (var stream = asm.GetManifestResourceStream(resourceName))
            {
                if (stream == null) throw new FileNotFoundException("Embedded resource missing: " + resourceName);
                if (File.Exists(targetPath) && new FileInfo(targetPath).Length == stream.Length)
                    return;
                string tmp = targetPath + ".tmp";
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.CopyTo(fs);
                }
                if (File.Exists(targetPath))
                {
                    try { File.Delete(targetPath); } catch { return; }
                }
                File.Move(tmp, targetPath);
            }
        }
    }

    internal static class DesktopRunner
    {
        public static void Run(bool startMinimized)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(startMinimized));
        }
    }

    internal sealed class StorageManager
    {
        private const int MaxDailySnapshots = 30;
        private readonly object _lock = new object();

        public string BaseDataRoot { get; private set; }
        public string DataDir { get; private set; }
        public string DataFilePath { get; private set; }
        public string BackupDir { get; private set; }
        public string AppHtmlDir { get; private set; }
        public string WebViewCacheDir { get; private set; }

        public StorageManager()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string localApp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NeoKingWorkLog");
            AppHtmlDir = Path.Combine(localApp, "app_v1");
            WebViewCacheDir = Path.Combine(localApp, "webview2_cache");
            Directory.CreateDirectory(AppHtmlDir);
            Directory.CreateDirectory(WebViewCacheDir);

            // Store data right inside the app's own folder, UNLESS the exe was dropped loosely on Desktop/Downloads or in a read-only folder
            if (!IsLooseUserFolder(exeDir) && IsDirectoryWritable(exeDir))
            {
                BaseDataRoot = exeDir;
            }
            else
            {
                BaseDataRoot = localApp;
            }

            DataDir = Path.Combine(BaseDataRoot, "data");
            BackupDir = Path.Combine(BaseDataRoot, "backups");
            DataFilePath = Path.Combine(DataDir, "worklog.json");
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(BackupDir);
        }

        private static bool IsLooseUserFolder(string dir)
        {
            try
            {
                string norm = Path.GetFullPath(dir).TrimEnd('\\', '/').ToLowerInvariant();
                string desktop = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)).TrimEnd('\\', '/').ToLowerInvariant();
                string userProf = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string downloads = Path.GetFullPath(Path.Combine(userProf, "Downloads")).TrimEnd('\\', '/').ToLowerInvariant();
                return norm == desktop || norm == downloads;
            }
            catch { return false; }
        }

        private static bool IsDirectoryWritable(string dir)
        {
            try
            {
                string probe = Path.Combine(dir, ".wl_write_probe_" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public string PrepareHtmlFile()
        {
            string htmlPath = Path.Combine(AppHtmlDir, "worklog.html");
            var asm = Assembly.GetExecutingAssembly();
            using (var stream = asm.GetManifestResourceStream("worklog.html"))
            {
                if (stream == null) throw new FileNotFoundException("Embedded worklog.html not found");
                using (var fs = new FileStream(htmlPath, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    stream.CopyTo(fs);
                }
            }
            return htmlPath;
        }

        public string ReadDataJson()
        {
            lock (_lock)
            {
                if (!File.Exists(DataFilePath)) return "";
                return File.ReadAllText(DataFilePath, new UTF8Encoding(false));
            }
        }

        public int GetBackupCount()
        {
            try
            {
                if (!Directory.Exists(BackupDir)) return 0;
                return Directory.GetFiles(BackupDir, "worklog-*.json").Length;
            }
            catch { return 0; }
        }

        public int SaveDataAtomic(string json)
        {
            lock (_lock)
            {
                Directory.CreateDirectory(DataDir);
                Directory.CreateDirectory(BackupDir);

                var utf8NoBom = new UTF8Encoding(false);
                string tmp = DataFilePath + ".tmp";
                File.WriteAllText(tmp, json, utf8NoBom);
                if (File.Exists(DataFilePath))
                {
                    File.Replace(tmp, DataFilePath, null);
                }
                else
                {
                    File.Move(tmp, DataFilePath);
                }

                // Automatic daily snapshot (overwrites today's daily snapshot, keeps up to 30 snapshots)
                string dailyName = "worklog-" + DateTime.Now.ToString("yyyy-MM-dd") + ".json";
                string dailyPath = Path.Combine(BackupDir, dailyName);
                File.WriteAllText(dailyPath, json, utf8NoBom);
                PruneOldBackups();
                return GetBackupCount();
            }
        }

        public string CreateManualSnapshot(string json, out int backupCount)
        {
            lock (_lock)
            {
                Directory.CreateDirectory(BackupDir);
                string fileName = "worklog-" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + ".json";
                string path = Path.Combine(BackupDir, fileName);
                File.WriteAllText(path, json, new UTF8Encoding(false));
                PruneOldBackups();
                backupCount = GetBackupCount();
                return fileName;
            }
        }

        private void PruneOldBackups()
        {
            try
            {
                var files = new DirectoryInfo(BackupDir)
                    .GetFiles("worklog-*.json")
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ToList();
                for (int i = MaxDailySnapshots; i < files.Count; i++)
                {
                    try { files[i].Delete(); } catch { }
                }
            }
            catch { }
        }
    }

    internal sealed class MainForm : Form
    {
        private const int HOTKEY_ID = 0x574C;
        private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunRegName = "NeoKingWorkLog";

        private readonly StorageManager _storage;
        private readonly JavaScriptSerializer _json;
        private readonly bool _startMinimized;

        private WebView2 _webView;
        private NotifyIcon _trayIcon;
        private ToolStripMenuItem _miAutoStart;
        private bool _allowRealExit = false;
        private bool _trayHintShown = false;
        private string _latestJsonCache = "";

        public MainForm(bool startMinimized)
        {
            _startMinimized = startMinimized;
            _storage = new StorageManager();
            _json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

            Text = "日迹 · 每日工作日志 v1.2.0 - Neo King";
            Width = 1280;
            Height = 820;
            MinimumSize = new Size(860, 560);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(246, 247, 249);

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }

            InitTrayIcon();
            InitWebViewControl();

            Load += MainForm_Load;
            FormClosing += MainForm_FormClosing;
            FormClosed += MainForm_FormClosed;
        }

        private void InitTrayIcon()
        {
            var menu = new ContextMenuStrip();

            var miOpen = new ToolStripMenuItem("打开工作日志 (Alt+J)");
            miOpen.Font = new Font(miOpen.Font, FontStyle.Bold);
            miOpen.Click += (s, e) => ShowAndFocus(true);

            var miSnap = new ToolStripMenuItem("立即创建备份快照");
            miSnap.Click += (s, e) => TriggerTraySnapshot();

            var miData = new ToolStripMenuItem("打开数据目录 (data)");
            miData.Click += (s, e) => OpenExplorer(_storage.DataDir);

            var miBak = new ToolStripMenuItem("打开自动备份目录 (backups)");
            miBak.Click += (s, e) => OpenExplorer(_storage.BackupDir);

            _miAutoStart = new ToolStripMenuItem("开机自动启动");
            _miAutoStart.CheckOnClick = true;
            _miAutoStart.Checked = GetAutoStart();
            _miAutoStart.Click += (s, e) =>
            {
                bool target = _miAutoStart.Checked;
                SetAutoStart(target);
                _miAutoStart.Checked = GetAutoStart();
                PostHostEvent("autoStartChanged", new Dictionary<string, object> { { "autoStart", _miAutoStart.Checked } });
            };

            var miExit = new ToolStripMenuItem("退出程序");
            miExit.Click += (s, e) =>
            {
                _allowRealExit = true;
                Close();
            };

            menu.Items.Add(miOpen);
            menu.Items.Add(miSnap);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miData);
            menu.Items.Add(miBak);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_miAutoStart);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miExit);

            _trayIcon = new NotifyIcon
            {
                Icon = Icon ?? SystemIcons.Application,
                Text = "日迹 · 每日工作日志 v1.2.0 (Neo King) - Alt+J 秒开",
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => ShowAndFocus(true);
        }

        private void InitWebViewControl()
        {
            _webView = new WebView2
            {
                Dock = DockStyle.Fill
            };
            Controls.Add(_webView);
        }

        private async void MainForm_Load(object sender, EventArgs e)
        {
            NativeMethods.RegisterHotKey(Handle, HOTKEY_ID, NativeMethods.MOD_ALT, NativeMethods.VK_J);

            if (_startMinimized)
            {
                BeginInvoke(new Action(() =>
                {
                    Hide();
                }));
            }

            try
            {
                _storage.PrepareHtmlFile();
                var env = await CoreWebView2Environment.CreateAsync(null, _storage.WebViewCacheDir);
                await _webView.EnsureCoreWebView2Async(env);

                var core = _webView.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = true;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = true;

                core.SetVirtualHostNameToFolderMapping(
                    "worklog.local",
                    _storage.AppHtmlDir,
                    CoreWebView2HostResourceAccessKind.Allow
                );
                core.WebMessageReceived += Core_WebMessageReceived;
                core.Navigate("https://worklog.local/worklog.html");
            }
            catch (Exception ex)
            {
                var r = MessageBox.Show(
                    "当前电脑尚未检测到 Microsoft Edge WebView2 运行时。\n\n点击「是」打开官方下载页面安装（装完重开本程序即可），或点击「否」直接使用默认浏览器打开网页版。\n\n详情：" + ex.Message,
                    "日迹 · 每日工作日志 (Neo King)",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning
                );
                if (r == DialogResult.Yes)
                {
                    try { Process.Start("https://developer.microsoft.com/zh-cn/microsoft-edge/webview2/"); } catch { }
                }
                else
                {
                    try
                    {
                        string htmlPath = _storage.PrepareHtmlFile();
                        Process.Start(new ProcessStartInfo(htmlPath) { UseShellExecute = true });
                    }
                    catch { }
                }
                _allowRealExit = true;
                Close();
            }
        }

        private void Core_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string raw = e.TryGetWebMessageAsString();
                if (string.IsNullOrEmpty(raw)) return;
                var req = _json.Deserialize<Dictionary<string, object>>(raw);
                if (req == null) return;

                object idObj = req.ContainsKey("id") ? req["id"] : 0;
                string action = req.ContainsKey("action") && req["action"] != null ? req["action"].ToString() : "";
                var payload = req.ContainsKey("payload") ? req["payload"] as Dictionary<string, object> : null;
                if (payload == null) payload = new Dictionary<string, object>();

                switch (action)
                {
                    case "getInit":
                        {
                            string existing = _storage.ReadDataJson();
                            _latestJsonCache = existing;
                            Reply(idObj, true, new Dictionary<string, object>
                            {
                                { "dataPath", _storage.DataFilePath },
                                { "backupDir", _storage.BackupDir },
                                { "backupCount", _storage.GetBackupCount() },
                                { "autoStart", GetAutoStart() },
                                { "rawJson", existing }
                            });
                            break;
                        }
                    case "saveData":
                        {
                            string dataJson = payload.ContainsKey("json") && payload["json"] != null ? payload["json"].ToString() : "";
                            if (!string.IsNullOrEmpty(dataJson))
                            {
                                _latestJsonCache = dataJson;
                                int bkCount = _storage.SaveDataAtomic(dataJson);
                                ReplyRaw(idObj, new Dictionary<string, object>
                                {
                                    { "ok", true },
                                    { "backupCount", bkCount }
                                });
                            }
                            else
                            {
                                ReplyError(idObj, "empty payload");
                            }
                            break;
                        }
                    case "createSnapshot":
                        {
                            string dataJson = payload.ContainsKey("json") && payload["json"] != null ? payload["json"].ToString() : _latestJsonCache;
                            if (string.IsNullOrEmpty(dataJson)) dataJson = _storage.ReadDataJson();
                            int bkCount;
                            string fileName = _storage.CreateManualSnapshot(dataJson ?? "{}", out bkCount);
                            ReplyRaw(idObj, new Dictionary<string, object>
                            {
                                { "ok", true },
                                { "fileName", fileName },
                                { "backupCount", bkCount }
                            });
                            break;
                        }
                    case "openFolder":
                        {
                            string target = payload.ContainsKey("target") && payload["target"] != null ? payload["target"].ToString() : "data";
                            OpenExplorer(target == "backups" ? _storage.BackupDir : _storage.DataDir);
                            ReplyRaw(idObj, new Dictionary<string, object> { { "ok", true } });
                            break;
                        }
                    case "setAutoStart":
                        {
                            bool enabled = payload.ContainsKey("enabled") && Convert.ToBoolean(payload["enabled"]);
                            SetAutoStart(enabled);
                            bool actual = GetAutoStart();
                            if (_miAutoStart != null) _miAutoStart.Checked = actual;
                            ReplyRaw(idObj, new Dictionary<string, object>
                            {
                                { "ok", true },
                                { "autoStart", actual }
                            });
                            break;
                        }
                    case "saveDialog":
                        {
                            string suggested = payload.ContainsKey("suggestedName") && payload["suggestedName"] != null ? payload["suggestedName"].ToString() : "export.txt";
                            string ext = payload.ContainsKey("ext") && payload["ext"] != null ? payload["ext"].ToString() : "txt";
                            string filterName = payload.ContainsKey("filterName") && payload["filterName"] != null ? payload["filterName"].ToString() : "文件";
                            string content = payload.ContainsKey("content") && payload["content"] != null ? payload["content"].ToString() : "";

                            using (var dlg = new SaveFileDialog())
                            {
                                dlg.FileName = suggested;
                                dlg.Filter = string.Format("{0} (*.{1})|*.{1}|所有文件 (*.*)|*.*", filterName, ext);
                                dlg.OverwritePrompt = true;
                                if (dlg.ShowDialog(this) == DialogResult.OK)
                                {
                                    File.WriteAllText(dlg.FileName, content, new UTF8Encoding(false));
                                    ReplyRaw(idObj, new Dictionary<string, object>
                                    {
                                        { "ok", true },
                                        { "cancelled", false },
                                        { "savedPath", dlg.FileName }
                                    });
                                }
                                else
                                {
                                    ReplyRaw(idObj, new Dictionary<string, object>
                                    {
                                        { "ok", true },
                                        { "cancelled", true }
                                    });
                                }
                            }
                            break;
                        }
                    default:
                        ReplyError(idObj, "Unknown action: " + action);
                        break;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("WebMessage error: " + ex);
            }
        }

        private void Reply(object id, bool ok, object data)
        {
            ReplyRaw(id, new Dictionary<string, object>
            {
                { "ok", ok },
                { "data", data }
            });
        }

        private void ReplyError(object id, string err)
        {
            ReplyRaw(id, new Dictionary<string, object>
            {
                { "ok", false },
                { "error", err }
            });
        }

        private void ReplyRaw(object id, Dictionary<string, object> body)
        {
            if (_webView == null || _webView.CoreWebView2 == null) return;
            body["type"] = "reply";
            body["id"] = id;
            string s = _json.Serialize(body);
            _webView.CoreWebView2.PostWebMessageAsString(s);
        }

        private void PostHostEvent(string eventName, Dictionary<string, object> extra = null)
        {
            if (_webView == null || _webView.CoreWebView2 == null) return;
            var msg = extra != null ? new Dictionary<string, object>(extra) : new Dictionary<string, object>();
            msg["type"] = "hostEvent";
            msg["event"] = eventName;
            _webView.CoreWebView2.PostWebMessageAsString(_json.Serialize(msg));
        }

        private void TriggerTraySnapshot()
        {
            try
            {
                string data = string.IsNullOrEmpty(_latestJsonCache) ? _storage.ReadDataJson() : _latestJsonCache;
                if (string.IsNullOrEmpty(data)) data = "{}";
                int count;
                string fname = _storage.CreateManualSnapshot(data, out count);
                PostHostEvent("snapshotCreated", new Dictionary<string, object>
                {
                    { "fileName", fname },
                    { "backupCount", count }
                });
                _trayIcon.ShowBalloonTip(2000, "日迹 · 工作日志", "已创建备份快照：" + fname, ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                _trayIcon.ShowBalloonTip(2500, "备份失败", ex.Message, ToolTipIcon.Error);
            }
        }

        private static void OpenExplorer(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
            }
            catch { }
        }

        private static bool GetAutoStart()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunRegPath, false))
                {
                    if (key == null) return false;
                    object v = key.GetValue(RunRegName);
                    return v != null && !string.IsNullOrEmpty(v.ToString());
                }
            }
            catch { return false; }
        }

        private static void SetAutoStart(bool enabled)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
                {
                    if (key == null) return;
                    if (enabled)
                        key.SetValue(RunRegName, "\"" + Application.ExecutablePath + "\" --minimized");
                    else
                        key.DeleteValue(RunRegName, false);
                }
            }
            catch { }
        }

        private void ShowAndFocus(bool focusInput)
        {
            Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            Activate();
            NativeMethods.SetForegroundWindow(Handle);
            if (_webView != null) _webView.Focus();
            if (focusInput)
                PostHostEvent("focusQuickInput");
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                if (Visible && WindowState != FormWindowState.Minimized && ContainsFocus)
                {
                    Hide();
                }
                else
                {
                    ShowAndFocus(true);
                }
                return;
            }
            if (m.Msg == Program.WM_WAKEUP)
            {
                ShowAndFocus(true);
                return;
            }
            base.WndProc(ref m);
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (!_allowRealExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!_trayHintShown)
                {
                    _trayHintShown = true;
                    _trayIcon.ShowBalloonTip(2200, "日迹 · 工作日志", "已隐藏到右下角托盘，按 Alt+J 可随时秒开；右键托盘图标可退出。", ToolTipIcon.Info);
                }
            }
        }

        private void MainForm_FormClosed(object sender, FormClosedEventArgs e)
        {
            try { NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID); } catch { }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace PhoneBoxGT7304Launcher
{
    internal static class JobObjectHelper
    {
        private const int JobObjectExtendedLimitInformation = 9;
        private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string lpName);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetInformationJobObject(
            IntPtr hJob,
            int infoType,
            IntPtr lpJobObjectInfo,
            uint cbJobObjectInfoLength);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

        public static IntPtr CreateKillOnCloseJob()
        {
            IntPtr hJob = CreateJobObject(IntPtr.Zero, null);
            if (hJob == IntPtr.Zero) return IntPtr.Zero;

            JOBOBJECT_EXTENDED_LIMIT_INFORMATION info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;

            int length = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
            IntPtr ptr = Marshal.AllocHGlobal(length);
            try
            {
                Marshal.StructureToPtr(info, ptr, false);
                SetInformationJobObject(hJob, JobObjectExtendedLimitInformation, ptr, (uint)length);
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
            return hJob;
        }

        public static void Assign(IntPtr hJob, Process process)
        {
            if (hJob != IntPtr.Zero && process != null && !process.HasExited)
            {
                AssignProcessToJobObject(hJob, process.Handle);
            }
        }
    }

    internal sealed class LogViewerForm : Form
    {
        private readonly TextBox _logBox;
        private readonly Label _statusLabel;
        private readonly Action _onStopServer;
        private readonly Action _onOpenEditor;
        private readonly Action _onClearLogs;

        public LogViewerForm(Action onOpenEditor, Action onClearLogs, Action onStopServer)
        {
            _onOpenEditor = onOpenEditor;
            _onClearLogs = onClearLogs;
            _onStopServer = onStopServer;

            Text = "PhoneBox GT-7304 (Porta 8765)";
            Size = new Size(760, 460);
            MinimumSize = new Size(520, 320);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(18, 20, 24);
            ForeColor = Color.FromArgb(230, 234, 240);

            Panel topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                Padding = new Padding(10, 6, 10, 6),
                BackColor = Color.FromArgb(26, 29, 36)
            };

            _statusLabel = new Label
            {
                Text = "Servidor ativo na porta 8765 (rodando em segundo plano)",
                AutoSize = false,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(80, 220, 140)
            };

            FlowLayoutPanel buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            Button btnEditor = CreateButton("Abrir Editor", Color.FromArgb(45, 55, 72));
            btnEditor.Click += (s, e) => { if (_onOpenEditor != null) _onOpenEditor(); };

            Button btnClear = CreateButton("Limpar", Color.FromArgb(45, 55, 72));
            btnClear.Click += (s, e) => { if (_onClearLogs != null) _onClearLogs(); };

            Button btnHide = CreateButton("Ocultar", Color.FromArgb(55, 65, 81));
            btnHide.Click += (s, e) => Hide();

            Button btnStop = CreateButton("Fechar PhoneBox", Color.FromArgb(180, 45, 55));
            btnStop.Click += (s, e) => { if (_onStopServer != null) _onStopServer(); };

            buttons.Controls.Add(btnEditor);
            buttons.Controls.Add(btnClear);
            buttons.Controls.Add(btnHide);
            buttons.Controls.Add(btnStop);

            topBar.Controls.Add(_statusLabel);
            topBar.Controls.Add(buttons);

            _logBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(12, 14, 18),
                ForeColor = Color.FromArgb(210, 220, 230),
                BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 9.5f),
                WordWrap = false
            };

            Controls.Add(_logBox);
            Controls.Add(topBar);
        }

        private static Button CreateButton(string text, Color backColor)
        {
            Button btn = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 28,
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = Color.White,
                Margin = new Padding(4, 1, 0, 1),
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular)
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        public void SetLogs(string text)
        {
            _logBox.Text = text ?? string.Empty;
            _logBox.SelectionStart = _logBox.TextLength;
            _logBox.ScrollToCaret();
        }

        public void AppendLogLine(string line)
        {
            if (_logBox.TextLength > 120000)
            {
                _logBox.Text = _logBox.Text.Substring(_logBox.TextLength - 60000);
            }
            _logBox.AppendText(line + Environment.NewLine);
        }

        public void SetStatus(string text, bool running)
        {
            _statusLabel.Text = text;
            _statusLabel.ForeColor = running
                ? Color.FromArgb(80, 220, 140)
                : Color.FromArgb(245, 110, 110);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }
    }

    internal sealed class TrayAppContext : ApplicationContext
    {
        private const int Port = 8765;
        private const int MaxLogLines = 600;

        private readonly string _baseDir;
        private readonly IntPtr _jobHandle;
        private readonly NotifyIcon _trayIcon;
        private readonly Icon _appIcon;
        private readonly Queue<string> _logBuffer = new Queue<string>(MaxLogLines);
        private readonly object _logLock = new object();
        private readonly SynchronizationContext _uiContext;

        private LogViewerForm _logForm;
        private Process _serverProcess;
        private bool _exiting;

        public TrayAppContext(string baseDir)
        {
            _baseDir = baseDir;
            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            _jobHandle = JobObjectHelper.CreateKillOnCloseJob();
            _appIcon = CreateTrayIcon();

            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem itemShow = new ToolStripMenuItem("Ver janela / Logs");
            itemShow.Font = new Font(itemShow.Font, FontStyle.Bold);
            itemShow.Click += (s, e) => ShowLogWindow();

            ToolStripMenuItem itemEditor = new ToolStripMenuItem("Abrir Editor (127.0.0.1:" + Port + ")");
            itemEditor.Click += (s, e) => OpenEditor();

            ToolStripMenuItem itemRestart = new ToolStripMenuItem("Reiniciar Servidor");
            itemRestart.Click += (s, e) => RestartServer();

            ToolStripMenuItem itemExit = new ToolStripMenuItem("Fechar PhoneBox (Encerrar Porta " + Port + ")");
            itemExit.Click += (s, e) => StopAndExit();

            menu.Items.Add(itemShow);
            menu.Items.Add(itemEditor);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(itemRestart);
            menu.Items.Add(itemExit);

            _trayIcon = new NotifyIcon
            {
                Icon = _appIcon,
                Text = "PhoneBox GT-7304 (Porta " + Port + ")",
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => ToggleLogWindow();

            StartServer();
        }

        private static Icon CreateTrayIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (SolidBrush bg = new SolidBrush(Color.FromArgb(20, 24, 31)))
                {
                    g.FillEllipse(bg, 1, 1, 30, 30);
                }
                using (Pen border = new Pen(Color.FromArgb(56, 189, 248), 2.5f))
                {
                    g.DrawEllipse(border, 2, 2, 27, 27);
                }
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(74, 222, 128)))
                {
                    g.FillEllipse(dot, 20, 20, 8, 8);
                }
                using (Font font = new Font("Segoe UI", 10f, FontStyle.Bold))
                using (SolidBrush textBrush = new SolidBrush(Color.White))
                {
                    g.DrawString("PB", font, textBrush, 4f, 7f);
                }

                IntPtr hIcon = bmp.GetHicon();
                return Icon.FromHandle(hIcon);
            }
        }

        private void StartServer()
        {
            string psScript = Path.Combine(_baseDir, "iniciar_phonebox.ps1");
            string serverExe = Path.Combine(_baseDir, "PhoneBoxServer.exe");

            ProcessStartInfo psi = new ProcessStartInfo();
            if (File.Exists(serverExe))
            {
                psi.FileName = serverExe;
                psi.Arguments = Port.ToString();
            }
            else if (File.Exists(psScript))
            {
                psi.FileName = "powershell.exe";
                psi.Arguments = string.Format("-NoProfile -NonInteractive -InputFormat None -ExecutionPolicy Bypass -File \"{0}\" -Port {1}", psScript, Port);
            }
            else
            {
                AppendLog("[ERRO] iniciar_phonebox.ps1 e PhoneBoxServer.exe nao encontrados em: " + _baseDir);
                UpdateStatus("Erro: arquivos do servidor nao encontrados", false);
                return;
            }

            psi.WorkingDirectory = _baseDir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;

            try
            {
                Process proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
                proc.OutputDataReceived += (s, e) => { if (e.Data != null) AppendLog(e.Data); };
                proc.ErrorDataReceived += (s, e) => { if (e.Data != null) AppendLog("[ERR] " + e.Data); };
                proc.Exited += (s, e) =>
                {
                    if (_exiting) return;
                    AppendLog("[AVISO] Servidor encerrado (codigo " + proc.ExitCode + ").");
                    UpdateStatus("Servidor encerrado (codigo " + proc.ExitCode + ")", false);
                };

                proc.Start();
                JobObjectHelper.Assign(_jobHandle, proc);
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                _serverProcess = proc;
                UpdateStatus("Servidor ativo na porta " + Port + " (rodando em segundo plano)", true);
            }
            catch (Exception ex)
            {
                AppendLog("[ERRO] Falha ao iniciar servidor: " + ex.Message);
                UpdateStatus("Falha ao iniciar servidor", false);
            }
        }

        private void AppendLog(string line)
        {
            lock (_logLock)
            {
                if (_logBuffer.Count >= MaxLogLines)
                {
                    _logBuffer.Dequeue();
                }
                _logBuffer.Enqueue(line);
            }

            _uiContext.Post(_ =>
            {
                if (_logForm != null && !_logForm.IsDisposed && _logForm.Visible)
                {
                    _logForm.AppendLogLine(line);
                }
            }, null);
        }

        private void UpdateStatus(string statusText, bool running)
        {
            _uiContext.Post(_ =>
            {
                if (_logForm != null && !_logForm.IsDisposed)
                {
                    _logForm.SetStatus(statusText, running);
                }
            }, null);
        }

        private void EnsureLogForm()
        {
            if (_logForm == null || _logForm.IsDisposed)
            {
                _logForm = new LogViewerForm(OpenEditor, ClearLogs, StopAndExit);
                _logForm.Icon = _appIcon;
            }
        }

        private void ShowLogWindow()
        {
            EnsureLogForm();
            lock (_logLock)
            {
                _logForm.SetLogs(string.Join(Environment.NewLine, _logBuffer.ToArray()));
                if (_logBuffer.Count > 0)
                {
                    _logForm.AppendLogLine(string.Empty);
                }
            }
            bool running = _serverProcess != null && !_serverProcess.HasExited;
            _logForm.SetStatus(
                running ? "Servidor ativo na porta " + Port + " (rodando em segundo plano)" : "Servidor parado",
                running);

            if (!_logForm.Visible)
            {
                _logForm.Show();
            }
            if (_logForm.WindowState == FormWindowState.Minimized)
            {
                _logForm.WindowState = FormWindowState.Normal;
            }
            _logForm.Activate();
        }

        private void ToggleLogWindow()
        {
            if (_logForm != null && !_logForm.IsDisposed && _logForm.Visible)
            {
                _logForm.Hide();
            }
            else
            {
                ShowLogWindow();
            }
        }

        private void ClearLogs()
        {
            lock (_logLock)
            {
                _logBuffer.Clear();
            }
            if (_logForm != null && !_logForm.IsDisposed)
            {
                _logForm.SetLogs(string.Empty);
            }
        }

        private static void OpenEditor()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "http://127.0.0.1:" + Port + "/editor",
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private void KillServerTree()
        {
            if (_serverProcess != null)
            {
                try
                {
                    if (!_serverProcess.HasExited)
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = "taskkill.exe",
                            Arguments = "/PID " + _serverProcess.Id + " /T /F",
                            CreateNoWindow = true,
                            UseShellExecute = false
                        }).WaitForExit(3000);
                    }
                }
                catch { }
                try { _serverProcess.Dispose(); } catch { }
                _serverProcess = null;
            }
        }

        private void RestartServer()
        {
            AppendLog("[INFO] Reiniciando servidor...");
            KillServerTree();
            StartServer();
        }

        private void StopAndExit()
        {
            if (_exiting) return;
            _exiting = true;

            KillServerTree();

            _trayIcon.Visible = false;
            _trayIcon.Dispose();

            if (_logForm != null && !_logForm.IsDisposed)
            {
                _logForm.Dispose();
            }

            ExitThread();
        }
    }

    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\PhoneBoxGT7304TrayLauncher", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show(
                        "O PhoneBox GT-7304 já está rodando em segundo plano.\nVerifique o ícone na área de ícones ocultos (bandeja do relógio).",
                        "PhoneBox GT-7304",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayAppContext(AppDomain.CurrentDomain.BaseDirectory));
                return 0;
            }
        }
    }
}

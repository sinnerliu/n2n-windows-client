using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;
using WindowsClient.App.ViewModels;

namespace WindowsClient.App
{
    public partial class App : System.Windows.Application
    {
        static App()
        {
            AppDomain.CurrentDomain.AssemblyResolve += new ResolveEventHandler(CurrentDomain_AssemblyResolve);
        }

        private static System.Reflection.Assembly CurrentDomain_AssemblyResolve(object sender, ResolveEventArgs args)
        {
            string name = new System.Reflection.AssemblyName(args.Name).Name;
            if (name == "WindowsClient.Core" || name == "WindowsClient.Infrastructure" || name == "WPFToolkit")
            {
                string resourceName = "WindowsClient.App.Resources." + name + ".dll";
                using (Stream stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (stream == null)
                    {
                        return null;
                    }
                    byte[] assemblyData = new byte[stream.Length];
                    stream.Read(assemblyData, 0, assemblyData.Length);
                    return System.Reflection.Assembly.Load(assemblyData);
                }
            }
            return null;
        }

        private Forms.NotifyIcon notifyIcon;
        private static Mutex appMutex;
        private static readonly string MutexName = "Global\\n2n-windows-client-v35-mutex";
        private static readonly string PipeName = "n2n-windows-client-v35-pipe";

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            bool createdNew;
            appMutex = new Mutex(true, MutexName, out createdNew);
            if (!createdNew)
            {
                try
                {
                    using (var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
                    {
                        client.Connect(1000);
                        using (var writer = new StreamWriter(client))
                        {
                            writer.WriteLine("RESTORE");
                            writer.Flush();
                        }
                    }
                }
                catch
                {
                }
                Shutdown();
                return;
            }

            var viewModel = new MainWindowViewModel();
            var window = new MainWindow
            {
                DataContext = viewModel,
            };

            MainWindow = window;
            ConfigureTray(window, viewModel);
            window.Show();
            viewModel.Initialize();

            StartPipeServer(window);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (notifyIcon != null)
            {
                notifyIcon.Dispose();
            }
            if (appMutex != null)
            {
                appMutex.Close();
                appMutex = null;
            }
            base.OnExit(e);
        }

        private void ConfigureTray(MainWindow window, MainWindowViewModel viewModel)
        {
            notifyIcon = new Forms.NotifyIcon
            {
                Text = "n2n-client",
                Visible = true,
                Icon = LoadTrayIcon(),
                ContextMenuStrip = BuildTrayMenu(window, viewModel),
            };

            notifyIcon.DoubleClick += (sender, args) => RestoreWindow(window);
        }

        private static System.Drawing.Icon LoadTrayIcon()
        {
            var resourceUri = new Uri("logo.ico", UriKind.Relative);
            var resourceInfo = System.Windows.Application.GetResourceStream(resourceUri);
            if (resourceInfo == null)
            {
                throw new InvalidOperationException("Embedded tray icon resource not found: logo.ico");
            }
            using (var stream = resourceInfo.Stream)
            {
                using (var buffer = new MemoryStream())
                {
                    byte[] copyBuffer = new byte[4096];
                    int bytesRead;
                    while ((bytesRead = stream.Read(copyBuffer, 0, copyBuffer.Length)) > 0)
                    {
                        buffer.Write(copyBuffer, 0, bytesRead);
                    }
                    buffer.Position = 0;
                    return new System.Drawing.Icon(buffer);
                }
            }
        }

        private Forms.ContextMenuStrip BuildTrayMenu(MainWindow window, MainWindowViewModel viewModel)
        {
            var menu = new Forms.ContextMenuStrip();

            var statusItem = new Forms.ToolStripMenuItem(string.Format("状态：{0}", viewModel.CurrentStatusDisplay)) { Enabled = false };
            var activeProfileItem = new Forms.ToolStripMenuItem(string.Format("当前连接：{0}", viewModel.ActiveProfileName)) { Enabled = false };
            var connectItem = new Forms.ToolStripMenuItem("连接当前所选配置");
            var disconnectItem = new Forms.ToolStripMenuItem("断开当前连接");
            var openMainWindowItem = new Forms.ToolStripMenuItem("打开主窗口");
            var exitItem = new Forms.ToolStripMenuItem("退出");

            connectItem.Click += (sender, args) => viewModel.ConnectSelectedCommand.Execute(null);
            disconnectItem.Click += (sender, args) => viewModel.DisconnectCommand.Execute(null);
            openMainWindowItem.Click += (sender, args) => RestoreWindow(window);
            exitItem.Click += (sender, args) =>
            {
                // 退出前先停止所有活动连接，避免 edge.exe 子进程残留后台
                viewModel.StopAllConnections();
                Shutdown();
            };

            viewModel.TrayStateChanged += (sender, args) =>
            {
                statusItem.Text = string.Format("状态：{0}", viewModel.CurrentStatusDisplay);
                activeProfileItem.Text = string.Format("当前连接：{0}", viewModel.ActiveProfileName);
            };

            menu.Items.Add(statusItem);
            menu.Items.Add(activeProfileItem);
            menu.Items.Add(connectItem);
            menu.Items.Add(disconnectItem);
            menu.Items.Add(openMainWindowItem);
            menu.Items.Add(exitItem);

            return menu;
        }

        private static void RestoreWindow(Window window)
        {
            window.Show();
            window.WindowState = WindowState.Normal;
            window.Activate();

            // 强行置前小技巧：通过 Topmost 属性的瞬间闪烁强制系统重排 Z-Order 并将焦点移交
            window.Topmost = true;
            window.Topmost = false;
            window.Focus();
        }

        private void StartPipeServer(Window window)
        {
            var thread = new Thread(delegate()
            {
                while (true)
                {
                    try
                    {
                        using (var server = new NamedPipeServerStream(PipeName, PipeDirection.In))
                        {
                            server.WaitForConnection();
                            using (var reader = new StreamReader(server))
                            {
                                var command = reader.ReadLine();
                                if (command == "RESTORE")
                                {
                                    window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Normal, new Action(delegate()
                                    {
                                        RestoreWindow(window);
                                    }));
                                }
                            }
                        }
                    }
                    catch
                    {
                        Thread.Sleep(1000);
                    }
                }
            })
            {
                IsBackground = true
            };
            thread.Start();
        }
    }
}

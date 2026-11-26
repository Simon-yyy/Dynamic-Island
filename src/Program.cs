using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace DynamicIsland
{
    public static class Program
    {
        private const string SingleInstanceMutexName = "Local\\DynamicIsland_SingleInstance_Mutex";
        private const string WakeUpEventName = "Local\\DynamicIsland_WakeUp_Event";

        [STAThread]
        public static void Main(string[] args)
        {
            Native.EnableDpiAwareness();

            string shot = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "--shot", StringComparison.OrdinalIgnoreCase))
                {
                    shot = args[i + 1];
                }
            }

            Mutex instanceMutex = null;
            EventWaitHandle wakeEvent = null;
            RegisteredWaitHandle waitReg = null;
            bool ownsMutex = false;

            if (string.IsNullOrEmpty(shot))
            {
                bool createdNew;
                instanceMutex = new Mutex(true, SingleInstanceMutexName, out createdNew);
                ownsMutex = createdNew;
                if (!createdNew)
                {
                    try
                    {
                        using (var existing = EventWaitHandle.OpenExisting(WakeUpEventName))
                        {
                            existing.Set();
                        }
                    }
                    catch { }
                    try { instanceMutex.Close(); } catch { }
                    return;
                }
            }

            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                var island = new IslandWindow(shot);
                app.MainWindow = island;

                if (ownsMutex)
                {
                    try
                    {
                        bool evCreated;
                        wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WakeUpEventName, out evCreated);
                        waitReg = ThreadPool.RegisterWaitForSingleObject(
                            wakeEvent,
                            delegate(object state, bool timedOut)
                            {
                                if (timedOut) return;
                                try
                                {
                                    island.Dispatcher.BeginInvoke(new Action(delegate
                                    {
                                        try { island.EnsureVisibleFromExternal(); } catch { }
                                    }));
                                }
                                catch { }
                            },
                            null,
                            -1,
                            false);
                    }
                    catch { }
                }

                island.Show();
                Pet.Load();          // 上次选过的宠物，这次开机还站在原来的位置
                app.Run();
            }
            finally
            {
                if (waitReg != null) { try { waitReg.Unregister(null); } catch { } }
                if (wakeEvent != null) { try { wakeEvent.Close(); } catch { } }
                if (instanceMutex != null)
                {
                    if (ownsMutex) { try { instanceMutex.ReleaseMutex(); } catch { } }
                    try { instanceMutex.Close(); } catch { }
                }
            }
        }
    }
}

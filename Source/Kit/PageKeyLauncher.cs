using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal sealed class PageKeyLauncher : NativeWindow, IDisposable
{
    const int TaskView = 0x26, F1 = 0x70, F2 = 0x71, F3 = 0x72, PageUp = 0x21, PageDown = 0x22, WM_HOTKEY = 0x312, WM_CLOSE = 0x10;
    const uint MOD_NOREPEAT = 0x4000;
    const string StopName = @"Local\RinDeskKit.Keys.v1";
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    delegate bool EnumProc(IntPtr h, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);

    static readonly int[] Codes={F1,F2,F3,PageUp,PageDown,TaskView};
    static string[] Targets;
    static readonly string Log=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"RinDeskKit\Data\keys-status.txt");
    static string Label(int k){return k==TaskView?"Ctrl + ↑":((Keys)k).ToString();}
    static IntPtr FindAppWindow(string name,string path)
    {
        var ids=new System.Collections.Generic.HashSet<int>();
        foreach(Process p in Process.GetProcessesByName(name))using(p){
            try{if(path!=null&&!String.Equals(p.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase))continue;if(!p.HasExited)ids.Add(p.Id);}catch{}
        }
        if (ids.Count == 0) return IntPtr.Zero;

        // MainWindowHandle can be the always-on-top ChatGPT tool pane.
        // Examine all top-level windows in Z order and skip tool and helper surfaces.
        const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        const int GW_OWNER = 4, DWMWA_CLOAKED = 14;
        IntPtr target = IntPtr.Zero;
        EnumWindows(delegate(IntPtr h, IntPtr data) {
            int pid, cloaked;
            GetWindowThreadProcessId(h, out pid);
            if (!ids.Contains(pid) || !IsWindowVisible(h) || GetWindow(h, GW_OWNER) != IntPtr.Zero)
                return true;
            if ((GetWindowLong(h, GWL_EXSTYLE) & (WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) != 0)
                return true;
            if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0)
                return true;
            if (IsIconic(h))
            {
                if (target == IntPtr.Zero) target = h;
                return true;
            }
            target = h;
            return false;
        }, IntPtr.Zero);
        return target;
    }

    static void OpenApp(int key)
    {
        string path=Targets[Array.IndexOf(Codes,key)];
        bool store=path.StartsWith(@"shell:AppsFolder\",StringComparison.OrdinalIgnoreCase);
        IntPtr target=store?FindAppWindow("ChatGPT",null):FindAppWindow(Path.GetFileNameWithoutExtension(path),path);
        if (target != IntPtr.Zero)
        {
            if (GetForegroundWindow() == target && !IsIconic(target))
            {
                ShowWindowAsync(target, 6); // SW_MINIMIZE
                return;
            }
            if (IsIconic(target))
            {
                ShowWindowAsync(target, 9);
                for (int i = 0; i < 20 && IsIconic(target); i++) Thread.Sleep(15);
            }
            if (GetForegroundWindow() == target || SetForegroundWindow(target)) return;
        }
        var start=store?new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),path)
            :new ProcessStartInfo(path){WorkingDirectory=Path.GetDirectoryName(path)};
        start.UseShellExecute = true;
        using (Process launched = Process.Start(start)) { }
    }

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    static void ShowTaskView() {
        var t = new System.Windows.Forms.Timer { Interval = 15 };
        int start = Environment.TickCount;
        t.Tick += delegate {
            if (unchecked(Environment.TickCount - start) > 5000) { t.Dispose(); return; }
            if (GetAsyncKeyState(17) < 0 || GetAsyncKeyState(38) < 0) return;
            t.Dispose();
            if (GetAsyncKeyState(18) < 0 || GetAsyncKeyState(16) < 0) return;
            keybd_event(91, 91, 1, UIntPtr.Zero);
            keybd_event(9, 15, 0, UIntPtr.Zero);
            keybd_event(9, 15, 2, UIntPtr.Zero);
            keybd_event(91, 91, 3, UIntPtr.Zero);
        };
        t.Start();
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            try {
                if (m.WParam.ToInt32() == TaskView) {
                    ShowTaskView();
                } else OpenApp(m.WParam.ToInt32());
            }
            catch (Exception e) { MessageBox.Show(e.Message, "RinDesk · 快捷键"); }
            return;
        }
        if (m.Msg == WM_CLOSE) { Application.ExitThread(); return; }
        base.WndProc(ref m);
    }

    void Run(EventWaitHandle stop)
    {
        CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
        var report=new System.Collections.Generic.List<string>();
        foreach(int k in Codes){
            var path=Targets[Array.IndexOf(Codes,k)];
            if(String.IsNullOrWhiteSpace(path))continue;
            if(k!=TaskView&&!path.StartsWith(@"shell:AppsFolder\",StringComparison.OrdinalIgnoreCase)&&!File.Exists(path))continue;
            report.Add(Label(k)+(RegisterHotKey(Handle,k,MOD_NOREPEAT|(k==TaskView?2u:0u),(uint)k)?" 已启用":" 已被占用"));
        }
        File.WriteAllLines(Log,report.ToArray());
        var wait = ThreadPool.RegisterWaitForSingleObject(stop, delegate(object state, bool timeout) {
            PostMessage(Handle, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }, null, Timeout.Infinite, true);
        try { Application.Run(); }
        finally { wait.Unregister(null); }
    }

    public void Dispose()
    {
        if (Handle == IntPtr.Zero) return;
        UnregisterHotKey(Handle, TaskView);
        UnregisterHotKey(Handle, F3);
        UnregisterHotKey(Handle, F2);
        UnregisterHotKey(Handle, F1);
        UnregisterHotKey(Handle, PageUp);
        UnregisterHotKey(Handle, PageDown);
        DestroyHandle();
    }

    [STAThread]
    static void Main(string[] args)
    {
        try
        {
            const string monitor=@"Local\RinDeskKit.Keys.Watch";
            if(args.Length==1&&args[0]=="--stop"){
                EventWaitHandle supervisor;
                if(EventWaitHandle.TryOpenExisting(monitor,out supervisor))using(supervisor)supervisor.Set();
                EventWaitHandle running;
                if(EventWaitHandle.TryOpenExisting(StopName,out running))using(running)running.Set();
                return;
            }
            if(args.Length==0){
                using(var done=new EventWaitHandle(false,EventResetMode.ManualReset,monitor,out bool owner)){
                    if(!owner)return;
                    int failed=0;
                    while(!done.WaitOne(0)){
                        var now=DateTime.UtcNow;
                        using(var child=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--bind"){UseShellExecute=false,CreateNoWindow=true})){
                            while(!child.WaitForExit(1000)){
                                if(done.WaitOne(0)){
                                    EventWaitHandle keys;
                                    if(EventWaitHandle.TryOpenExisting(StopName,out keys))using(keys)keys.Set();
                                    child.WaitForExit(2500);
                                    return;
                                }
                            }
                        }
                        failed=(DateTime.UtcNow-now).TotalSeconds<15?failed+1:0;
                        if(failed>=3||done.WaitOne(3000))return;
                    }
                }
                return;
            }
            if(args.Length!=1||args[0]!="--bind")return;
            Targets=File.ReadAllLines(Path.Combine(Path.GetDirectoryName(Log),"keys.ini"));
            if(Targets.Length!=6)return;
            bool first;
            using (var stop = new EventWaitHandle(false, EventResetMode.ManualReset, StopName, out first))
            {
                if (!first) return;
                using (var launcher = new PageKeyLauncher()) launcher.Run(stop);
            }
        }
        catch (Exception e) { MessageBox.Show(e.Message, "RinDesk · 快捷键"); }
    }
}









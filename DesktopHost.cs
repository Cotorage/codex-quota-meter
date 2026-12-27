using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// Keep a handle to this launch, so an exit is detected even if the PID is reused.
internal sealed class DesktopHost : WaitHandle
{
    const string Family = "OpenAI.Codex_2p2nqsd0c76g0";
    const int QueryLimitedInformation = 0x1000, Synchronize = 0x100000;
    [DllImport("kernel32.dll")]
    static extern SafeWaitHandle OpenProcess(int rights, bool inherit, int pid);
    [DllImport("kernel32.dll")]
    static extern bool ProcessIdToSessionId(int pid, out int session);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int GetPackageFamilyName(SafeWaitHandle process, ref int length, StringBuilder name);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(SafeWaitHandle process, int flags, StringBuilder path, ref int length);

    internal readonly int Pid;
    DesktopHost(int pid, SafeWaitHandle handle) { Pid=pid; SafeWaitHandle=handle; }

    internal static DesktopHost Open(int pid)
    {
        if(pid<=0) return null;
        var handle=OpenProcess(QueryLimitedInformation|Synchronize,false,pid);
        try {
            int session;
            if(handle.IsInvalid || !ProcessIdToSessionId(pid,out session)) return null;
            using(var self=Process.GetCurrentProcess()) if(session!=self.SessionId) return null;
            var buffer=new StringBuilder(512);
            int size=buffer.Capacity;
            if(GetPackageFamilyName(handle,ref size,buffer)!=0 ||
               !String.Equals(buffer.ToString(),Family,StringComparison.OrdinalIgnoreCase)) return null;
            size=buffer.Capacity;
            if(!QueryFullProcessImageName(handle,0,buffer,ref size) ||
               !String.Equals(Path.GetFileName(buffer.ToString()),"ChatGPT.exe",StringComparison.OrdinalIgnoreCase)) return null;
            var host=new DesktopHost(pid,handle);
            handle=null; // Ownership transferred to the wait handle.
            if(!host.WaitOne(0)) return host;
            host.Dispose();
            return null;
        } finally { if(handle!=null) handle.Dispose(); }
    }

    internal static DesktopHost Resolve(string[] args)
    {
        int i=Array.IndexOf(args,"--follow");
        // A scheduled event supplies the original launch PID. A second activation
        // that has already exited must never attach to the older running app.
        if(i>=0 && i+1<args.Length && args[i+1]!="" && args[i+1]!="$(LaunchPid)") {
            int pid;
            return Int32.TryParse(args[i+1],NumberStyles.None,CultureInfo.InvariantCulture,out pid)
                ? Open(pid) : null;
        }
        // Double-click or on-demand task execution has no launch event.
        return PetTracker.FindDesktop();
    }
}

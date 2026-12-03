using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

internal static class ObserverPermissions {
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetProcessMitigationPolicy(IntPtr process,int policy,ref uint flags,UIntPtr size);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetHandleInformation(SafeFileHandle handle,out uint flags);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetHandleInformation(SafeFileHandle handle,uint mask,uint flags);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool DuplicateHandle(IntPtr source,IntPtr handle,IntPtr target,out SafeFileHandle copy,uint access,bool inherit,uint options);
    [DllImport("kernelbase.dll",SetLastError=true)]
    static extern bool CompareObjectHandles(SafeFileHandle first,SafeFileHandle second);
    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool OpenProcessToken(IntPtr process,uint access,out SafeFileHandle token);
    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool DuplicateToken(SafeFileHandle token,int level,out SafeFileHandle duplicate);
    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool IsTokenRestricted(SafeFileHandle token);
    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool GetTokenInformation(SafeFileHandle token,int kind,IntPtr data,int size,out int needed);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string file,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern SafeFileHandle OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool QueryFullProcessImageName(SafeFileHandle process,uint flags,System.Text.StringBuilder path,ref int length);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetProcessTimes(SafeFileHandle process,out long birth,out long exit,out long kernel,out long user);
    internal static void CheckFixtureProcess(Process observer,int pid,string expected,DateTime birth) {
        SafeFileHandle token,copy;
        if(!OpenProcessToken(observer.Handle,0xa,out token))throw new Win32Exception();
        using(token){
            if(!DuplicateToken(token,2,out copy))throw new Win32Exception();
            using(copy)
            using(WindowsIdentity.Impersonate(copy.DangerousGetHandle()))
            using(var process=OpenProcess(0x1000,false,pid)) {
                if(process.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error(),"Fixture PROCESS_QUERY_LIMITED_INFORMATION");
                int size=1024;
                var path=new System.Text.StringBuilder(size);
                if(!QueryFullProcessImageName(process,0,path,ref size))throw new Win32Exception(Marshal.GetLastWin32Error(),"Fixture QueryFullProcessImageName");
                long stamp,x,k,u;
                if(!GetProcessTimes(process,out stamp,out x,out k,out u))throw new Win32Exception(Marshal.GetLastWin32Error(),"Fixture GetProcessTimes");
                if(!String.Equals(path.ToString(),expected,StringComparison.OrdinalIgnoreCase) || DateTime.FromFileTimeUtc(stamp).Ticks/10!=birth.ToUniversalTime().Ticks/10)
                    throw new IOException("Restricted process query did not reproduce the fixture identity");
            }
        }
    }

    // These handles request access only. No helper code or test body writes file contents through them.
    static int Access(string path,uint access,bool directory) {
        using(var handle=CreateFile(path,access,7,IntPtr.Zero,3,directory?0x02000000u:0u,IntPtr.Zero))
            return handle.IsInvalid ? Marshal.GetLastWin32Error() : 0;
    }
    static int[] InspectRights(SafeFileHandle token,string records,string sample,string config,string protectedFile) {
        SafeFileHandle impersonation;
        if(!DuplicateToken(token,2,out impersonation))throw new Win32Exception();
        using(impersonation)
        using(WindowsIdentity.Impersonate(impersonation.DangerousGetHandle())) {
            // FILE_ADD_FILE on the records directory, FILE_READ_DATA and FILE_WRITE_DATA on ordinary files.
            return new[]{Access(records,2,true),Access(sample,1,false),Access(sample,2,false),Access(config,2,false),Access(protectedFile,2,false),Access(config,1,false)};
        }
    }
    static string Digest(string path) {
        using(var input=File.OpenRead(path))using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(input));
    }
    internal static string Hash(byte[] data) {
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(data)).Replace("-","").ToLowerInvariant();
    }
    internal static void CheckStartupHandles(string root,Func<Process> start,Action<bool,string> check) {
        string sentinel=Path.Combine(root,"inheritable-sentinel.bin");
        File.WriteAllText(sentinel,"fixed inheritance probe");
        string before=Digest(sentinel);
        using(var file=new FileStream(sentinel,FileMode.Open,FileAccess.Write,FileShare.ReadWrite)) {
            var source=file.SafeFileHandle;
            uint previous,active;
            if(!GetHandleInformation(source,out previous) || !SetHandleInformation(source,1,1))throw new Win32Exception();
            try {
                if(!GetHandleInformation(source,out active) || (active&1)==0)throw new IOException("Sentinel was not inheritable");
                using(var self=Process.GetCurrentProcess()){
                    SafeFileHandle control;
                    if(!DuplicateHandle(self.Handle,source.DangerousGetHandle(),self.Handle,out control,0,false,2))throw new Win32Exception();
                    using(control)check(CompareObjectHandles(source,control),"Same-handle sentinel positive control");
                    var worker=start();
                    SafeFileHandle candidate;
                    if(DuplicateHandle(worker.Handle,source.DangerousGetHandle(),self.Handle,out candidate,0,false,2)) {
                        using(candidate)check(!CompareObjectHandles(source,candidate),"Collector slot belongs to a different object than inheritable write sentinel");
                    } else {
                        int error=Marshal.GetLastWin32Error();
                        if(error!=6)throw new Win32Exception(error);
                        check(true,"Actual worker did not inherit the open writable sentinel");
                    }
                }
            } finally {
                if(!SetHandleInformation(source,1,previous&1))throw new Win32Exception();
            }
        }
        check(before==Digest(sentinel),"Inheritable sentinel kept its original SHA-256");
    }
    static int TokenValue(SafeFileHandle token,int kind) {
        int size;
        GetTokenInformation(token,kind,IntPtr.Zero,0,out size);
        if(size<4 || size>1048576)throw new Win32Exception();
        var data=Marshal.AllocHGlobal(size);
        try {
            if(!GetTokenInformation(token,kind,data,size,out size))throw new Win32Exception();
            if(kind==25) {
                var label=new SecurityIdentifier(Marshal.ReadIntPtr(data));
                return Int32.Parse(label.Value.Split('-').Last());
            }
            return Marshal.ReadInt32(data);
        } finally { Marshal.FreeHGlobal(data); }
    }
    internal static void Check(Process observer,string sandbox,string records,string sample,Action<bool,string> check,Process baseline=null,string ordinaryConfig=null) {
        string expected=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ClaudeNetworkObserver.exe");
        check(String.Equals(observer.MainModule.FileName,expected,StringComparison.OrdinalIgnoreCase),"Probe actual packaged worker");
        uint flags=0;
        if(!GetProcessMitigationPolicy(observer.Handle,13,ref flags,(UIntPtr)4))throw new Win32Exception();
        check((flags&1)==1,"Kernel reports NoChildProcessCreation on the packaged worker");
        string config=ordinaryConfig??Path.Combine(sandbox,"outside-test-settings.json"),protectedFile=Path.Combine(sandbox,"fixture-protected.txt");
        if(ordinaryConfig==null)File.WriteAllText(config,"{\"fixture\":true}");
        File.WriteAllText(protectedFile,"protected fixture");
        var originalAcl=File.GetAccessControl(protectedFile);
        var acl=File.GetAccessControl(protectedFile);
        using(var identity=WindowsIdentity.GetCurrent())
            acl.AddAccessRule(new FileSystemAccessRule(identity.User,FileSystemRights.WriteData|FileSystemRights.AppendData,AccessControlType.Deny));
        File.SetAccessControl(protectedFile,acl);
        try {
            string[] inputs={sample,config,protectedFile};
            string[] before=inputs.Select(Digest).ToArray();
            using(var host=Process.GetCurrentProcess()) {
                foreach(var proc in new[]{host,baseline,observer}.Where(p=>p!=null)) {
                    SafeFileHandle token;
                    if(!OpenProcessToken(proc.Handle,0x0a,out token))throw new Win32Exception();
                    using(token) {
                        var rights=InspectRights(token,records,sample,config,protectedFile);
                        bool worker=proc==observer, restricted=IsTokenRestricted(token);
                        int restrictSids=TokenValue(token,11),elevation=TokenValue(token,20),container=TokenValue(token,29),level=TokenValue(token,25);
                        check(worker ? restricted && restrictSids==1 && level==0 && elevation==0 && container==0 : !restricted,
                            "Actual token restriction status for "+(worker?"current collector":proc==baseline?"previous collector":"host"));
                        check(rights.SequenceEqual(worker ? new[]{5,0,5,5,5,0}:new[]{0,0,0,0,5,0}),
                            "Same-file access checks for "+(worker?"current collector":proc==baseline?"previous collector":"host")+": "+String.Join(",",rights));
                        Console.WriteLine("PERMISSIONS {0}: restricted={1} restricting-SIDs={2} elevated={3} AppContainer={4} integrity=0x{6:x}; [record-add,selected-read,selected-write,sibling-write,DACL-denied-write,sibling-read]={5}",
                            worker?"packaged worker":proc==baseline?"previous packaged worker":"ordinary host",restricted,restrictSids,elevation,container,String.Join(",",rights),level);
                    }
                }
            }
            check(before.SequenceEqual(inputs.Select(Digest)),"Selected log, writable sibling config and protected fixture are byte-identical");
            Console.WriteLine("NoChildProcessCreation={0}; network guard is implemented in code; access probes use local files only.",flags);
        } finally {
            acl.SetSecurityDescriptorBinaryForm(originalAcl.GetSecurityDescriptorBinaryForm(),AccessControlSections.Access);
            File.SetAccessControl(protectedFile,acl);
        }
    }
}

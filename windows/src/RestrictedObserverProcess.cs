using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace ClaudeLauncher {
    // The only child launched with this token is the hash-checked observer. Never accept a target PID or a command line.
    internal sealed class RestrictedObserverProcess : IDisposable {
        const uint TokenQuery=8, TokenDuplicate=2, TokenAssignPrimary=1, TokenAdjustDefault=0x80;
        const uint DisableMaxPrivilege=1, WriteRestricted=8;
        const uint ExtendedStartupInfo=0x80000, NoWindow=0x08000000, UnicodeEnvironment=0x400, CreateSuspended=4;
        const uint InheritHandle=1;
        const int HandleList=0x00020002, ChildProcessPolicy=0x0002000e;
        static readonly IntPtr Self=new IntPtr(-1);
        [StructLayout(LayoutKind.Sequential)] struct SidEntry { public IntPtr Sid; public uint Attributes; }
        [StructLayout(LayoutKind.Sequential)] struct Startup {
            public int cb; public IntPtr reserved,desktop,title;
            public uint x,y,xSize,ySize,xChars,yChars,fill,flags;
            public ushort show,reservedSize;public IntPtr reservedData,stdin,stdout,stderr;
        }
        [StructLayout(LayoutKind.Sequential)] struct StartupEx { public Startup info;public IntPtr attributes; }
        [StructLayout(LayoutKind.Sequential)] struct ChildInfo { public IntPtr process,thread;public int pid,tid; }
        [DllImport("advapi32.dll",SetLastError=true)] static extern bool OpenProcessToken(IntPtr process,uint desired,out SafeFileHandle token);
        [DllImport("advapi32.dll",SetLastError=true)] static extern bool CreateRestrictedToken(SafeFileHandle token,uint flags,uint disableCount,IntPtr disabled,
            uint deleteCount,IntPtr deleted,uint restrictCount,ref SidEntry restricted,out SafeFileHandle result);
        [DllImport("advapi32.dll",SetLastError=true)] static extern bool GetTokenInformation(SafeFileHandle token,int kind,IntPtr data,int length,out int needed);
        [DllImport("advapi32.dll",SetLastError=true)] static extern bool SetTokenInformation(SafeFileHandle token,int kind,ref IntPtr acl,int length);
        [DllImport("advapi32.dll",SetLastError=true)] static extern bool SetTokenInformation(SafeFileHandle token,int kind,ref SidEntry label,int length);
        [DllImport("advapi32.dll",SetLastError=true,CharSet=CharSet.Unicode)] static extern bool CreateProcessAsUserW(SafeFileHandle token,string image,StringBuilder cmd,
            IntPtr processSecurity,IntPtr threadSecurity,bool inherit,uint flags,IntPtr environment,string directory,ref StartupEx startup,out ChildInfo info);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool CreatePipe(out SafeFileHandle read,out SafeFileHandle write,IntPtr security,int size);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetHandleInformation(SafeFileHandle file,uint mask,uint value);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool InitializeProcThreadAttributeList(IntPtr list,int count,int flags,ref UIntPtr size);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool UpdateProcThreadAttribute(IntPtr list,uint flags,IntPtr attribute,IntPtr value,UIntPtr size,IntPtr old,IntPtr result);
        [DllImport("kernel32.dll")] static extern void DeleteProcThreadAttributeList(IntPtr list);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool DuplicateHandle(IntPtr source,SafeFileHandle file,SafeFileHandle child,
            out IntPtr duplicate,uint desired,bool inherit,uint options);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool TerminateProcess(SafeFileHandle process,uint exitCode);
        [DllImport("kernel32.dll",SetLastError=true)] static extern uint ResumeThread(SafeFileHandle thread);
        [DllImport("kernelbase.dll",SetLastError=true)] static extern bool CompareObjectHandles(SafeFileHandle a,SafeProcessHandle b);

        SafeFileHandle processHandle;
        internal Process Process { get; private set; }
        internal StreamWriter Input { get; private set; }
        internal StreamReader Output { get; private set; }

        static void Require(bool ok) { if(!ok)throw new Win32Exception(Marshal.GetLastWin32Error()); }
        static void SetUntrustedIntegrity(SafeFileHandle token) {
            var sid=new SecurityIdentifier("S-1-16-0");
            var bytes=new byte[sid.BinaryLength];sid.GetBinaryForm(bytes,0);
            var pinned=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            try {
                var label=new SidEntry { Sid=pinned.AddrOfPinnedObject(), Attributes=0x20 }; // SE_GROUP_INTEGRITY
                Require(SetTokenInformation(token,25,ref label,Marshal.SizeOf(typeof(SidEntry))+bytes.Length));
            } finally {pinned.Free();}
        }
        // The Windows loader reopens objects it creates. Let this token pass its own second access check
        // on newly created objects. No existing desktop, user file, host token or directory ACL is changed.
        static void GrantNewObjectAccess(SafeFileHandle token,SecurityIdentifier restriction) {
            const int TokenDefaultDacl=6;
            int size;GetTokenInformation(token,TokenDefaultDacl,IntPtr.Zero,0,out size);
            if(size<IntPtr.Size || size>65536+IntPtr.Size)throw new InvalidDataException();
            var buffer=Marshal.AllocHGlobal(size);
            try {
                Require(GetTokenInformation(token,TokenDefaultDacl,buffer,size,out size));
                var aclPointer=Marshal.ReadIntPtr(buffer);
                if(aclPointer==IntPtr.Zero)throw new InvalidDataException();
                var bytes=new byte[(ushort)Marshal.ReadInt16(aclPointer,2)];
                Marshal.Copy(aclPointer,bytes,0,bytes.Length);
                var acl=new RawAcl(bytes,0);
                acl.InsertAce(acl.Count,new CommonAce(AceFlags.None,AceQualifier.AccessAllowed,0x10000000,restriction,false,null));
                bytes=new byte[acl.BinaryLength];acl.GetBinaryForm(bytes,0);
                var pinned=GCHandle.Alloc(bytes,GCHandleType.Pinned);
                try {
                    var address=pinned.AddrOfPinnedObject();
                    Require(SetTokenInformation(token,TokenDefaultDacl,ref address,IntPtr.Size));
                } finally {pinned.Free();}
            } finally {Marshal.FreeHGlobal(buffer);}
        }
        static SafeFileHandle MakeToken() {
            SafeFileHandle token; Require(OpenProcessToken(Self,TokenQuery|TokenDuplicate|TokenAssignPrimary|TokenAdjustDefault,out token));
            using(token) {
                byte[] id=Guid.NewGuid().ToByteArray();
                string sid="S-1-5-11361879";
                for(int i=0;i<id.Length;i+=4)sid+="-"+BitConverter.ToUInt32(id,i).ToString(System.Globalization.CultureInfo.InvariantCulture);
                var restriction=new SecurityIdentifier(sid);
                byte[] data=new byte[restriction.BinaryLength]; restriction.GetBinaryForm(data,0);
                var pinned=GCHandle.Alloc(data,GCHandleType.Pinned);
                try {
                    var entry=new SidEntry { Sid=pinned.AddrOfPinnedObject() };
                    SafeFileHandle reduced;
                    Require(CreateRestrictedToken(token,WriteRestricted|DisableMaxPrivilege,0,IntPtr.Zero,0,IntPtr.Zero,1,ref entry,out reduced));
                    try {
                        GrantNewObjectAccess(reduced,restriction);
                        SetUntrustedIntegrity(reduced);
                        return reduced;
                    } catch {reduced.Dispose();throw;}
                } finally {pinned.Free();}
            }
        }

        // Only path exclusions and record location need environment data. Never copy the launcher's environment block.
        static string ChildEnvironment(string recordBase) {
            return "APPDATA="+KnownFolderPaths.Get(Environment.SpecialFolder.ApplicationData)+"\0LOCALAPPDATA="+recordBase+
                "\0SystemRoot="+Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\0USERPROFILE="+
                KnownFolderPaths.Get(Environment.SpecialFolder.UserProfile)+"\0\0";
        }
        static ChildInfo CreateChild(string path,string recordBase,SafeFileHandle childInput,SafeFileHandle childOutput,SafeFileHandle token) {
            UIntPtr size=UIntPtr.Zero;
            InitializeProcThreadAttributeList(IntPtr.Zero,2,0,ref size);
            if(size==UIntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
            var list=Marshal.AllocHGlobal(checked((int)size.ToUInt64()));
            IntPtr handles=IntPtr.Zero,policy=IntPtr.Zero,env=IntPtr.Zero;
            bool initialized=false;
            try {
                Require(InitializeProcThreadAttributeList(list,2,0,ref size)); initialized=true;
                handles=Marshal.AllocHGlobal(IntPtr.Size*2);
                Marshal.WriteIntPtr(handles,childInput.DangerousGetHandle());
                Marshal.WriteIntPtr(handles,IntPtr.Size,childOutput.DangerousGetHandle());
                Require(UpdateProcThreadAttribute(list,0,new IntPtr(HandleList),handles,(UIntPtr)(2*IntPtr.Size),IntPtr.Zero,IntPtr.Zero));
                policy=Marshal.AllocHGlobal(4);Marshal.WriteInt32(policy,1); // PROCESS_CREATION_CHILD_PROCESS_RESTRICTED
                Require(UpdateProcThreadAttribute(list,0,new IntPtr(ChildProcessPolicy),policy,(UIntPtr)4,IntPtr.Zero,IntPtr.Zero));
                var si=new StartupEx { attributes=list,info=new Startup { cb=Marshal.SizeOf(typeof(StartupEx)),flags=0x100,
                    stdin=childInput.DangerousGetHandle(),stdout=childOutput.DangerousGetHandle(),stderr=childOutput.DangerousGetHandle() }};
                env=Marshal.StringToHGlobalUni(ChildEnvironment(recordBase));
                // Set inherit flags only on the two child endpoints, after all other preparation.
                Require(SetHandleInformation(childInput,InheritHandle,InheritHandle));
                Require(SetHandleInformation(childOutput,InheritHandle,InheritHandle));
                ChildInfo child;
                Require(CreateProcessAsUserW(token,path,new StringBuilder("\""+path+"\" --restricted"),IntPtr.Zero,IntPtr.Zero,true,
                    ExtendedStartupInfo|UnicodeEnvironment|NoWindow|CreateSuspended,env,Path.GetDirectoryName(path),ref si,out child));
                return child;
            } finally {
                if(initialized)DeleteProcThreadAttributeList(list);
                Marshal.FreeHGlobal(list);Marshal.FreeHGlobal(handles);Marshal.FreeHGlobal(policy);Marshal.FreeHGlobal(env);
            }
        }

        internal static RestrictedObserverProcess Start(string path,string recordBase) {
            SafeFileHandle toChild=null,fromChild=null,childInput=null,childOutput=null;
            var session=new RestrictedObserverProcess();
            try {
                Require(CreatePipe(out childInput,out toChild,IntPtr.Zero,0));
                Require(CreatePipe(out fromChild,out childOutput,IntPtr.Zero,0));
                ChildInfo created;
                using(var token=MakeToken())created=CreateChild(path,recordBase,childInput,childOutput,token);
                session.processHandle=new SafeFileHandle(created.process,true);
                using(var thread=new SafeFileHandle(created.thread,true)) {
                    childInput.Dispose();childOutput.Dispose();
                    session.Process=Process.GetProcessById(created.pid);
                    // Bind diagnostics/events to the same process object as the original creation handle.
                    Require(CompareObjectHandles(session.processHandle,session.Process.SafeHandle));
                    Require(ResumeThread(thread)!=UInt32.MaxValue);
                }
                session.Input=new StreamWriter(new FileStream(toChild,FileAccess.Write),new UTF8Encoding(false)){AutoFlush=true};toChild=null;
                session.Output=new StreamReader(new FileStream(fromChild,FileAccess.Read),Encoding.UTF8);fromChild=null;
                return session;
            } catch {
                session.Terminate();session.Dispose();throw;
            } finally {
                if(childInput!=null)childInput.Dispose();if(childOutput!=null)childOutput.Dispose();
                if(toChild!=null)toChild.Dispose();if(fromChild!=null)fromChild.Dispose();
            }
        }
        internal long DuplicateAppendHandle(SafeFileHandle exclusivelyCreated) {
            IntPtr childFile;
            // FILE_APPEND_DATA | FILE_READ_ATTRIBUTES | SYNCHRONIZE. Pass no existing handle rights through.
            Require(DuplicateHandle(Self,exclusivelyCreated,processHandle,out childFile,0x00100084,false,0));
            return childFile.ToInt64();
        }
        internal void Terminate() { if(processHandle!=null && !processHandle.IsClosed)TerminateProcess(processHandle,1); }
        public void Dispose() {
            if(Input!=null){try {Input.Dispose();}catch(IOException){}}
            if(Output!=null)Output.Dispose();
            if(Process!=null)Process.Dispose();
            if(processHandle!=null)processHandle.Dispose();
        }
    }
}

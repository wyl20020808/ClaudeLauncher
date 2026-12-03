using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ClaudeLauncher {
    // The host chooses every writable name. It walks from the local volume using
    // directory handles and holds them against rename until the file exists.
    internal static class ObserverRecordFile {
        const uint Append=4, Traverse=0x20, ReadAttributes=0x80, Sync=0x100000;
        const uint Open=1, CreateNew=2, OpenIf=3;
        const uint DirectoryFile=1, NonDirectoryFile=0x40, Synchronous=0x20, OpenReparsePoint=0x200000;
        const uint CaseInsensitive=0x40, DontReparse=0x1000;

        [StructLayout(LayoutKind.Sequential)]
        struct UnicodeName { internal ushort Length, MaximumLength; internal IntPtr Buffer; }
        [StructLayout(LayoutKind.Sequential)]
        struct ObjectAttributes {
            internal int Length; internal IntPtr RootDirectory, ObjectName;
            internal uint Attributes; internal IntPtr SecurityDescriptor, SecurityQualityOfService;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct IoStatus { internal IntPtr Status, Information; }
        [StructLayout(LayoutKind.Sequential)]
        struct AttributeTag { internal FileAttributes Attributes; internal uint ReparseTag; }

        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool GetFileInformationByHandleEx(SafeFileHandle file,int kind,out AttributeTag info,uint size);
        [DllImport("ntdll.dll")]
        static extern int NtCreateFile(out SafeFileHandle file,uint access,ref ObjectAttributes attributes,
            out IoStatus status,IntPtr allocation,uint fileAttributes,uint share,uint disposition,uint options,IntPtr extra,uint extraLength);
        [DllImport("ntdll.dll")]
        static extern uint RtlNtStatusToDosError(int status);

        static void VerifyDirectory(SafeFileHandle file) {
            AttributeTag info;
            if(!GetFileInformationByHandleEx(file,9,out info,(uint)Marshal.SizeOf(typeof(AttributeTag))))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            if((info.Attributes & (FileAttributes.Directory|FileAttributes.ReparsePoint))!=FileAttributes.Directory)
                throw new InvalidDataException("记录目录含重定向或不是普通目录。");
        }
        static SafeFileHandle OpenChild(SafeFileHandle parent,string name,bool directory,uint disposition) {
            var text=new UnicodeName { Length=checked((ushort)(name.Length*2)),MaximumLength=checked((ushort)((name.Length+1)*2)) };
            text.Buffer=Marshal.StringToHGlobalUni(name);
            IntPtr objectName=IntPtr.Zero;
            try {
                objectName=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(UnicodeName)));
                Marshal.StructureToPtr(text,objectName,false);
                var attributes=new ObjectAttributes {
                    Length=Marshal.SizeOf(typeof(ObjectAttributes)),RootDirectory=parent.DangerousGetHandle(),
                    ObjectName=objectName,Attributes=CaseInsensitive|DontReparse
                };
                SafeFileHandle file;
                IoStatus io;
                int status=NtCreateFile(out file,ReadAttributes|Sync|(directory?Traverse:Append),ref attributes,out io,
                    IntPtr.Zero,0,directory?3u:1u,disposition,(directory?DirectoryFile:NonDirectoryFile)|Synchronous|OpenReparsePoint,IntPtr.Zero,0);
                GC.KeepAlive(parent);
                if(status<0){
                    if(file!=null)file.Dispose();
                    throw new Win32Exception((int)RtlNtStatusToDosError(status));
                }
                return file;
            } finally {
                Marshal.FreeHGlobal(objectName);
                Marshal.FreeHGlobal(text.Buffer);
            }
        }

        internal static SafeFileHandle Create(string localAppData,bool session,out string name) {
            name=null;
            string path=Path.GetFullPath(localAppData),volume=Path.GetPathRoot(path);
            if(!String.Equals(path,localAppData,StringComparison.OrdinalIgnoreCase) || volume.Length!=3 ||
                volume[1]!=':' || new DriveInfo(volume).DriveType!=DriveType.Fixed)
                throw new InvalidDataException("记录根必须是本地固定磁盘上的绝对路径。");
            var directories=new List<SafeFileHandle>();
            try {
                var current=CreateFile(volume,ReadAttributes|Traverse|Sync,3,IntPtr.Zero,3,0x02000000|OpenReparsePoint,IntPtr.Zero);
                if(current.IsInvalid){int error=Marshal.GetLastWin32Error();current.Dispose();throw new Win32Exception(error);}
                directories.Add(current);
                VerifyDirectory(current);
                var components=new List<string>(path.Substring(volume.Length).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries));
                int baseCount=components.Count;
                components.Add("Claude Master");components.Add("Network Records");
                for(int i=0;i<components.Count;i++) {
                    current=OpenChild(current,components[i],true,i<baseCount?Open:OpenIf);
                    directories.Add(current);
                    VerifyDirectory(current);
                }
                string stamp=DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'",CultureInfo.InvariantCulture);
                name=(session?"session-":"report-")+stamp+"-"+Guid.NewGuid().ToString("N")+(session?".jsonl":".txt");
                return OpenChild(current,name,false,CreateNew);
            } finally {
                for(int i=directories.Count-1;i>=0;i--)directories[i].Dispose();
            }
        }
    }
}

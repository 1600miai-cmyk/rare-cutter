# Compresses a .tar with Windows' own LZMS, which Windows 10 and 11 can both read (Windows 10's tar.exe cannot read .xz).
# Output: blocks of [packed size][original size][data], read by LocalRenderer.ExtractEngine.
param([Parameter(Mandatory)][string]$Tar,[Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
Add-Type -TypeDefinition @'
using System;using System.ComponentModel;using System.IO;using System.Runtime.InteropServices;
public static class EnginePacker {
 const int Lzms=5,Block=64*1024*1024;
 [DllImport("cabinet.dll",SetLastError=true)] static extern bool CreateCompressor(int algorithm,IntPtr allocation,out IntPtr handle);
 [DllImport("cabinet.dll",SetLastError=true)] static extern bool Compress(IntPtr handle,byte[] data,UIntPtr size,byte[] packed,UIntPtr room,out UIntPtr used);
 [DllImport("cabinet.dll")] static extern bool CloseCompressor(IntPtr handle);
 public static void Pack(string source,string target){
  IntPtr handle;
  if(!CreateCompressor(Lzms,IntPtr.Zero,out handle))throw new Win32Exception();
  try{
   using(var input=File.OpenRead(source))using(var output=new BinaryWriter(File.Create(target))){
    var data=new byte[Block];var packed=new byte[Block+65536];
    for(;;){
     int count=0,read;
     while(count<Block && (read=input.Read(data,count,Block-count))>0)count+=read;
     if(count==0)break;
     UIntPtr used;
     if(!Compress(handle,data,(UIntPtr)count,packed,(UIntPtr)packed.Length,out used))throw new Win32Exception();
     output.Write((int)used);output.Write(count);output.Write(packed,0,(int)used);
    }
   }
  }finally{CloseCompressor(handle);}
 }
}
'@
[EnginePacker]::Pack((Resolve-Path -LiteralPath $Tar).Path,$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output))

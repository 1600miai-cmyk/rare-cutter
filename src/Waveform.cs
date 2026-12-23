using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

// Read the first audio stream as PCM without decoding video or writing a sidecar.
static class Waveform {
 const int Audio=-3, AllStreams=-2;
 [DllImport("mfplat.dll")] static extern int MFStartup(int version,int flags);
 [DllImport("mfplat.dll")] static extern int MFShutdown();
 [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IntPtr type);
 [DllImport("mfreadwrite.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int MFCreateSourceReaderFromURL(string path,IntPtr attributes,out IntPtr reader);
 delegate int SelectStream(IntPtr reader,int stream,int selected);
 delegate int SetType(IntPtr reader,int stream,IntPtr reserved,IntPtr type);
 delegate int SetGuid(IntPtr type,ref Guid key,ref Guid value);
 delegate int SetInteger(IntPtr type,ref Guid key,int value);
 delegate int ReadSample(IntPtr reader,int stream,int flags,out int index,out int status,out long stamp,out IntPtr sample);
 delegate int GetBuffer(IntPtr sample,out IntPtr buffer);
 delegate int LockBuffer(IntPtr buffer,out IntPtr bytes,out int capacity,out int length);
 delegate int UnlockBuffer(IntPtr buffer);
 delegate int GetDuration(IntPtr sample,out long duration);

 static T Method<T>(IntPtr instance,int slot) where T:class{
  IntPtr table=Marshal.ReadIntPtr(instance);
  return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table,slot*IntPtr.Size),typeof(T));
 }
 static void Check(int result){if(result<0)Marshal.ThrowExceptionForHR(result);}
 static void Attribute(IntPtr type,string key,string value){
  var id=new Guid(key);
  var format=new Guid(value);
  Check(Method<SetGuid>(type,24)(type,ref id,ref format));
 }

 public static double[] Read(string file,double seconds,CancellationToken token){
  var levels=new double[4096];
  Check(MFStartup(0x20070,0));
  IntPtr reader=IntPtr.Zero,type=IntPtr.Zero;
  try{
   Check(MFCreateSourceReaderFromURL(file,IntPtr.Zero,out reader));
   // IMFSourceReader: disable video before selecting audio.
   var select=Method<SelectStream>(reader,4);
   Check(select(reader,AllStreams,0));
   if(select(reader,Audio,1)<0)return levels;
   Check(MFCreateMediaType(out type));
   Attribute(type,"48eba18e-f8c9-4687-bf11-0a74c9f96a8f","73647561-0000-0010-8000-00aa00389b71");
   Attribute(type,"f7e34c9a-42e8-4714-b74b-cb29d72c35e5","00000001-0000-0010-8000-00aa00389b71");
   var bits=new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");
   Check(Method<SetInteger>(type,21)(type,ref bits,16));
   Check(Method<SetType>(reader,7)(reader,Audio,IntPtr.Zero,type));
   var read=Method<ReadSample>(reader,9);
   var samples=new short[16384];
   double binsPerTick=levels.Length/(seconds*TimeSpan.TicksPerSecond);
   while(true){
    token.ThrowIfCancellationRequested();
    int index,status;
    long stamp;
    IntPtr sample;
    Check(read(reader,Audio,0,out index,out status,out stamp,out sample));
    if(sample!=IntPtr.Zero){
     try{
      long length;
      if(Method<GetDuration>(sample,37)(sample,out length)<0)length=0;
      IntPtr buffer;
      Check(Method<GetBuffer>(sample,41)(sample,out buffer));
      try{
       IntPtr data;
       int capacity,bytes;
       Check(Method<LockBuffer>(buffer,3)(buffer,out data,out capacity,out bytes));
       try{
        int count=bytes/2;
        if(samples.Length<count)samples=new short[count];
        Marshal.Copy(data,samples,0,count);
        double first=stamp*binsPerTick;
        double step=length*binsPerTick/Math.Max(1,count);
        for(int i=0;i<count;i++){
         int bin=(int)(first+i*step);
         if(bin<0 || bin>=levels.Length)continue;
         levels[bin]=Math.Max(levels[bin],Math.Abs((int)samples[i])/32768.0);
        }
       }finally{Method<UnlockBuffer>(buffer,4)(buffer);}
      }finally{Marshal.Release(buffer);}
     }finally{Marshal.Release(sample);}
    }
    if((status&2)!=0)break;
    if((status&1)!=0)throw new IOException("Audio could not be decoded");
   }
   return levels;
  }finally{
   if(type!=IntPtr.Zero)Marshal.Release(type);
   if(reader!=IntPtr.Zero)Marshal.Release(reader);
   MFShutdown();
  }
 }
}

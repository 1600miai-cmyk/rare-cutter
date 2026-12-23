using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

partial class RareCut {
 // Reads what tools/pack-engine.ps1 writes: [packed size][original size][data], compressed by Windows itself.
 static class Unpacker {
  const int Lzms=5,LargestBlock=64*1024*1024;
  [DllImport("cabinet.dll",SetLastError=true)]
  static extern bool CreateDecompressor(int algorithm,IntPtr allocation,out IntPtr handle);
  [DllImport("cabinet.dll",SetLastError=true)]
  static extern bool Decompress(IntPtr handle,byte[] packed,UIntPtr packedSize,byte[] data,UIntPtr size,IntPtr written);
  [DllImport("cabinet.dll")]
  static extern bool CloseDecompressor(IntPtr handle);

  static byte[] Unpack(byte[] packed,int size){
   IntPtr handle;
   if(!CreateDecompressor(Lzms,IntPtr.Zero,out handle))throw new System.ComponentModel.Win32Exception();
   try{
    var data=new byte[size];
    if(!Decompress(handle,packed,(UIntPtr)packed.Length,data,(UIntPtr)size,IntPtr.Zero))throw new System.ComponentModel.Win32Exception();
    return data;
   }finally{CloseDecompressor(handle);}
  }

  // The blocks are independent, so each one is unpacked on its own core.
  public static Queue<Task<byte[]>> Start(Stream source){
   var blocks=new Queue<Task<byte[]>>();
   using(var reader=new BinaryReader(source)){
    while(source.Position<source.Length){
     int packedSize=reader.ReadInt32(),size=reader.ReadInt32();
     if(size<=0 || size>LargestBlock || packedSize<=0 || packedSize>source.Length)throw new InvalidDataException("The video engine is damaged.");
     var packed=reader.ReadBytes(packedSize);
     blocks.Enqueue(Task.Run(()=>Unpack(packed,size)));
    }
   }
   return blocks;
  }
 }

 sealed class LocalRenderer : IDisposable {
  readonly string folder;
  readonly CancellationToken token;
  public LocalRenderer(CancellationToken cancellation){
   token=cancellation;
   folder=Path.Combine(Path.GetTempPath(),"RareCut-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(folder);
   try{
    ExtractEngine();
   }catch{Dispose();throw;}
  }

  void ExtractEngine(){
   // Unpack from the assembly into the Windows archive reader. Windows 10's tar.exe cannot read .xz.
   token.ThrowIfCancellationRequested();
   var info=new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"tar.exe"),"-xf -"){
    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=folder,
    RedirectStandardInput=true,RedirectStandardError=true
   };
   var blocks=Unpacker.Start(typeof(RareCut).Assembly.GetManifestResourceStream("engine.tar.lzms"));
   using(var extractor=System.Diagnostics.Process.Start(info)){
    var errors=extractor.StandardError.ReadToEndAsync();
    try{
     using(var input=extractor.StandardInput.BaseStream){
      while(blocks.Count>0){
       var block=blocks.Dequeue().GetAwaiter().GetResult();
       token.ThrowIfCancellationRequested();
       input.Write(block,0,block.Length);
      }
     }
    }finally{
     extractor.WaitForExit();
    }
    token.ThrowIfCancellationRequested();
    if(extractor.ExitCode!=0)throw new IOException("Video engine extraction failed · "+errors.Result.Trim());
   }
  }

  public void Dispose(){
   try{Directory.Delete(folder,true);}
   catch(IOException){}
   catch(UnauthorizedAccessException){}
  }
  static string Number(double n){return n.ToString("0.########",System.Globalization.CultureInfo.InvariantCulture);}
  static string Quote(string s){return "\""+s+"\"";}

  void Run(string program,string arguments,Action pulse){
   token.ThrowIfCancellationRequested();
   var info=new System.Diagnostics.ProcessStartInfo(Path.Combine(folder,program),arguments){
    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=folder,RedirectStandardError=true
   };
   using(var process=System.Diagnostics.Process.Start(info)){
    var errors=process.StandardError.ReadToEndAsync();
    while(!process.WaitForExit(160)){
     if(token.IsCancellationRequested){
      try{process.Kill();}catch(InvalidOperationException){}
      process.WaitForExit();
      token.ThrowIfCancellationRequested();
     }
     if(pulse!=null)pulse();
    }
    token.ThrowIfCancellationRequested();
    if(process.ExitCode!=0){
     var error=errors.Result.Trim();
     if(error.Length>350)error=error.Substring(error.Length-350);
     throw new IOException(program+" · "+error);
    }
   }
  }

  public void CheckFiles(){
   foreach(string file in new[]{"ffmpeg.exe","rife-ncnn-vulkan.exe","vcomp140.dll",@"rife-v4.6\flownet.bin"})
    if(!File.Exists(Path.Combine(folder,file)))throw new IOException("Missing from the video engine: "+file);
   FF("-f lavfi -i testsrc=duration=0.2 -f null -");
  }
  void FF(string args){
   Run("ffmpeg.exe","-nostdin -hide_banner -loglevel error -y "+args,null);
  }
  const string Encode=" -c:v h264_nvenc -preset p5 -rc vbr -cq 16 -b:v 0 -pix_fmt yuv420p ";
  // Reading, GPU and saving threads. The GPU waits for the PNG files, so larger processors get more of those.
  static readonly string RifeThreads=
   Math.Max(2,Math.Min(4,Environment.ProcessorCount/4))+":2:"+Math.Max(2,Math.Min(8,Environment.ProcessorCount/2));
  const string Audio=" -c:a aac -b:a 192k -movflags +faststart ";

  public string Render(string input,string destination,double start,double end,int rate,bool ai,
                       double source,uint width,uint height,IProgress<double> progress){
   var temp=Path.Combine(Path.GetDirectoryName(destination),".rarecut-"+Guid.NewGuid().ToString("N")+".mp4");
   string seek="-ss "+Number(start)+" -t "+Number(end-start)+" -i "+Quote(input);
   string scale="scale="+width+":"+height+":flags=lanczos,setsar=1";
   try{
    if(ai){
     int frames=Math.Max(1,(int)Math.Round((end-start)*rate));
     RenderBatches(input,start,end,frames,rate,source,scale,progress);
     FF("-f concat -safe 1 -i parts.txt "+seek+" -map 0:v:0 -map 1:a? -c:v copy "+Audio+" -t "+Number(end-start)+" "+Quote(temp));
    }else{
     FF(seek+" -map 0:v:0 -map 0:a? -vf fps="+rate+","+scale+Encode+Audio+Quote(temp));
    }
    token.ThrowIfCancellationRequested();
    return PublishClip(temp,destination);
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }

  void RenderBatches(string input,double start,double end,int frames,int rate,double source,
                     string scale,IProgress<double> progress){
   int baseRate=Math.Max(1,(int)Math.Round(source));
   string incoming=Path.Combine(folder,"incoming");
   string generated=Path.Combine(folder,"generated");
   var parts=new List<string>();
   // One look-ahead frame keeps motion continuous between bounded batches.
   for(int first=0;first<frames;first+=rate*2){
    token.ThrowIfCancellationRequested();
    int count=Math.Min(rate*2,frames-first);
    double at=start+(double)first/rate;
    int needed=(int)Math.Ceiling((double)count*baseRate/rate)+1;
    Directory.CreateDirectory(incoming);
    Directory.CreateDirectory(generated);
    FF("-ss "+Number(at)+" -t "+Number(end-at)+" -i "+Quote(input)+
       " -an -vf fps="+baseRate+":round=up,"+scale+" -frames:v "+needed+" -compression_level 1 incoming/%08d.png");
    int available=Directory.GetFiles(incoming,"*.png").Length;
    if(available==0)throw new IOException("No decodable frame at "+Number(at)+" s.");
    int produced=Math.Max(count,(int)Math.Round((double)available*rate/baseRate));
    if(available==1){
     for(int n=1;n<=count;n++)File.Copy(Path.Combine(incoming,"00000001.png"),Path.Combine(generated,n.ToString("D8")+".png"));
    }else{
     Run("rife-ncnn-vulkan.exe","-i incoming -o generated -m rife-v4.6 -n "+produced+" -f %08d.png -j "+RifeThreads,delegate{
      int ready=Directory.GetFiles(generated,"*.png").Length;
      progress.Report(96.0*(first+count*Math.Min(1.0,(double)ready/produced))/frames);
     });
    }
    if(Directory.GetFiles(generated,"*.png").Length<count)throw new IOException("Incomplete RIFE interpolation.");
    string part="part"+parts.Count+".mp4";
    FF("-framerate "+rate+" -start_number 1 -i generated/%08d.png -frames:v "+count+Encode+" -video_track_timescale 90000 "+part);
    parts.Add("file "+part);
    Directory.Delete(incoming,true);
    Directory.Delete(generated,true);
    progress.Report(96.0*(first+count)/frames);
   }
   File.WriteAllLines(Path.Combine(folder,"parts.txt"),parts);
  }
 }
}

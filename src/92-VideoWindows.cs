using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace BNBIntelligence {
 // Reads and writes MP4 with Media Foundation, the video component of Windows itself: nothing is downloaded or installed.
 // The N editions of Windows come without it, so every fault here ends as a VideoException with an explanation, and the PNG keeps working.
 public sealed class VideoException:Exception {public VideoException(string text,Exception inner=null):base(text,inner){}}

 static class MediaFoundation {
  // The order of the methods is the binary contract. The unused ones only keep the place of the others.
  [ComImport,Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  internal interface IAttributes {
   void A1();void A2();void A3();void A4();[PreserveSig]int GetUINT32(ref Guid key,out int value);[PreserveSig]int GetUINT64(ref Guid key,out long value);void A7();[PreserveSig]int GetGUID(ref Guid key,out Guid value);void A9();void A10();void A11();void A12();
   [PreserveSig]int GetBlob(ref Guid key,[Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=2)]byte[] data,int size,out int used);void A14();void A15();void A16();void A17();void A18();
   [PreserveSig]int SetUINT32(ref Guid key,int value);[PreserveSig]int SetUINT64(ref Guid key,long value);void A21();[PreserveSig]int SetGUID(ref Guid key,ref Guid value);void A23();void A24();void A25();void A26();void A27();void A28();void A29();void A30();
  }
  [ComImport,Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  internal interface IMediaType {
   void A1();void A2();void A3();void A4();[PreserveSig]int GetUINT32(ref Guid key,out int value);[PreserveSig]int GetUINT64(ref Guid key,out long value);void A7();[PreserveSig]int GetGUID(ref Guid key,out Guid value);void A9();void A10();void A11();void A12();
   [PreserveSig]int GetBlob(ref Guid key,[Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=2)]byte[] data,int size,out int used);void A14();void A15();void A16();void A17();void A18();
   [PreserveSig]int SetUINT32(ref Guid key,int value);[PreserveSig]int SetUINT64(ref Guid key,long value);void A21();[PreserveSig]int SetGUID(ref Guid key,ref Guid value);
  }
  [ComImport,Guid("045fa593-8799-42b8-bc8d-8968c6453507"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  internal interface IBuffer {[PreserveSig]int Lock(out IntPtr data,out int max,out int length);[PreserveSig]int Unlock();[PreserveSig]int GetCurrentLength(out int length);[PreserveSig]int SetCurrentLength(int length);[PreserveSig]int GetMaxLength(out int length);}
  [ComImport,Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  internal interface ISample {
   void A1();void A2();void A3();void A4();void A5();void A6();void A7();void A8();void A9();void A10();void A11();void A12();void A13();void A14();void A15();void A16();void A17();void A18();void A19();void A20();void A21();void A22();void A23();void A24();void A25();void A26();void A27();void A28();void A29();void A30();
   void GetSampleFlags();void SetSampleFlags();[PreserveSig]int GetSampleTime(out long time);[PreserveSig]int SetSampleTime(long time);[PreserveSig]int GetSampleDuration(out long time);[PreserveSig]int SetSampleDuration(long time);void GetBufferCount();void GetBufferByIndex();[PreserveSig]int ConvertToContiguousBuffer(out IBuffer buffer);[PreserveSig]int AddBuffer(IBuffer buffer);
  }
  [ComImport,Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  internal interface ISinkWriter {
   [PreserveSig]int AddStream(IMediaType target,out int stream);[PreserveSig]int SetInputMediaType(int stream,IMediaType input,IAttributes encoder);[PreserveSig]int BeginWriting();[PreserveSig]int WriteSample(int stream,ISample sample);void SendStreamTick();void PlaceMarker();void NotifyEndOfSegment();void Flush();[PreserveSig]int Finish();
  }
  [ComImport,Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  internal interface ISourceReader {
   void GetStreamSelection();[PreserveSig]int SetStreamSelection(int stream,[MarshalAs(UnmanagedType.Bool)]bool on);[PreserveSig]int GetNativeMediaType(int stream,int index,out IMediaType type);[PreserveSig]int GetCurrentMediaType(int stream,out IMediaType type);[PreserveSig]int SetCurrentMediaType(int stream,IntPtr reserved,IMediaType type);
   [PreserveSig]int SetCurrentPosition(ref Guid format,ref Variant position);[PreserveSig]int ReadSample(int stream,int control,out int actual,out int flags,out long time,out ISample sample);void Flush();void GetServiceForStream();[PreserveSig]int GetPresentationAttribute(int stream,ref Guid key,out Variant value);
  }
  [StructLayout(LayoutKind.Explicit,Size=24)]internal struct Variant {[FieldOffset(0)]public short Type;[FieldOffset(8)]public long Number;}

  [DllImport("mfplat.dll",ExactSpelling=true)]static extern int MFStartup(int version,int flags);
  [DllImport("mfplat.dll",ExactSpelling=true)]static extern int MFShutdown();
  [DllImport("mfplat.dll",ExactSpelling=true)]static extern int MFCreateMediaType(out IMediaType type);
  [DllImport("mfplat.dll",ExactSpelling=true)]static extern int MFCreateAttributes(out IAttributes attributes,int size);
  [DllImport("mfplat.dll",ExactSpelling=true)]internal static extern int MFCreateSample(out ISample sample);
  [DllImport("mfplat.dll",ExactSpelling=true)]internal static extern int MFCreateMemoryBuffer(int size,out IBuffer buffer);
  [DllImport("mfplat.dll",ExactSpelling=true)]internal static extern int MFGetStrideForBitmapInfoHeader(int format,int width,out int stride);
  [DllImport("mfreadwrite.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]internal static extern int MFCreateSinkWriterFromURL(string url,IntPtr stream,IAttributes attributes,out ISinkWriter writer);
  [DllImport("mfreadwrite.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]internal static extern int MFCreateSourceReaderFromURL(string url,IAttributes attributes,out ISourceReader reader);

  static Guid Key(string s){return new Guid(s);}
  internal static readonly Guid Major=Key("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"),Sub=Key("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),Bitrate=Key("20332624-fb0d-4d9e-bd0d-cbf6786c102e"),Interlace=Key("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"),FrameSize=Key("1652c33d-d6b2-4012-b834-72030849a37d"),FrameRate=Key("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"),
   PixelAspect=Key("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"),Stride=Key("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"),Rotation=Key("c380465d-2271-428c-9b83-ecea3b4a85c1"),Aperture=Key("d7388766-18fe-48c6-a177-ee894867c8c4"),VideoProcessing=Key("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d"),Length=Key("6c990d33-bb8e-477a-8598-0d5d96fcd88a"),
   Video=Key("73646976-0000-0010-8000-00aa00389b71"),Rgb32=Key("00000016-0000-0010-8000-00aa00389b71"),H264=Key("34363248-0000-0010-8000-00aa00389b71");
  internal const int FirstVideo=unchecked((int)0xFFFFFFFC),AllStreams=unchecked((int)0xFFFFFFFE),Source=unchecked((int)0xFFFFFFFF);

  internal static void Ok(int result,string step){if(result<0)throw new VideoException(step+" (código 0x"+result.ToString("X8")+")");}
  internal const string Missing="Este Windows não tem os recursos de vídeo (Media Foundation). Nas edições N, instale o Pacote de Recursos de Mídia em Configurações, Recursos opcionais. A exportação em PNG continua funcionando.";
  // Everything runs in a thread of its own, outside the interface thread. Faults of the component become one clear message.
  internal static void Run(Action work){
   if(Environment.OSVersion.Platform!=PlatformID.Win32NT)throw new VideoException("Vídeo só funciona no Windows.");Exception fault=null;
   var thread=new System.Threading.Thread(()=>{
    try{int start=MFStartup(0x20070,0);if(start<0)throw new VideoException(Missing);try{work();}finally{MFShutdown();}}
    catch(DllNotFoundException e){fault=new VideoException(Missing,e);}catch(EntryPointNotFoundException e){fault=new VideoException(Missing,e);}catch(COMException e){fault=new VideoException("O Windows recusou o vídeo: "+e.Message,e);}catch(InvalidCastException e){fault=new VideoException("O Windows recusou o vídeo: "+e.Message,e);}catch(Exception e){fault=e;}
   }){IsBackground=true,Name="Video"};thread.SetApartmentState(System.Threading.ApartmentState.MTA);thread.Start();thread.Join();if(fault!=null){if(fault is VideoException||fault is OperationCanceledException)throw fault;throw new VideoException(fault.Message,fault);}
  }
  internal static IMediaType Type(Guid sub){IMediaType t;Ok(MFCreateMediaType(out t),"Formato de vídeo não criado");Set(t,Major,Video);Set(t,Sub,sub);return t;}
  internal static IAttributes Options(){IAttributes a;Ok(MFCreateAttributes(out a,1),"Opções de vídeo não criadas");return a;}
  internal static void Set(IMediaType t,Guid key,Guid value){Ok(t.SetGUID(ref key,ref value),"Formato de vídeo recusado");}
  internal static void Set(IMediaType t,Guid key,int value){Ok(t.SetUINT32(ref key,value),"Formato de vídeo recusado");}
  internal static void Set(IMediaType t,Guid key,int high,int low){Ok(t.SetUINT64(ref key,((long)high<<32)|(uint)low),"Formato de vídeo recusado");}
  internal static int Get(IMediaType t,Guid key,int missing){int v;return t.GetUINT32(ref key,out v)<0?missing:v;}
  internal static void Free(object com){if(com!=null&&Marshal.IsComObject(com))Marshal.ReleaseComObject(com);}
 }

 // H.264 in MP4, without sound. Create, use and dispose inside MediaFoundation.Run.
 sealed class VideoWriter:IDisposable {
  readonly int width,height,fps;readonly int stream;MediaFoundation.ISinkWriter writer;long frames;
  public VideoWriter(string path,int w,int h,int rate,int bitrate){
   width=w;height=h;fps=rate;MediaFoundation.Ok(MediaFoundation.MFCreateSinkWriterFromURL(path,IntPtr.Zero,null,out writer),"Arquivo MP4 não criado");MediaFoundation.IMediaType output=null,input=null;
   try{
    output=MediaFoundation.Type(MediaFoundation.H264);MediaFoundation.Set(output,MediaFoundation.Bitrate,bitrate);Common(output);MediaFoundation.Ok(writer.AddStream(output,out stream),"Este Windows não tem o codificador H.264. A exportação em PNG continua funcionando");
    // Positive stride: the first line of the memory is the top of the picture, as in LockBits.
    input=MediaFoundation.Type(MediaFoundation.Rgb32);MediaFoundation.Set(input,MediaFoundation.Stride,w*4);Common(input);MediaFoundation.Ok(writer.SetInputMediaType(stream,input,null),"Este Windows não tem o codificador H.264. A exportação em PNG continua funcionando");MediaFoundation.Ok(writer.BeginWriting(),"Gravação do MP4 não iniciada");
   }catch{Dispose();throw;}finally{MediaFoundation.Free(output);MediaFoundation.Free(input);}
  }
  void Common(MediaFoundation.IMediaType t){MediaFoundation.Set(t,MediaFoundation.Interlace,2);MediaFoundation.Set(t,MediaFoundation.FrameSize,width,height);MediaFoundation.Set(t,MediaFoundation.FrameRate,fps,1);MediaFoundation.Set(t,MediaFoundation.PixelAspect,1,1);}
  public void Add(Bitmap frame){
   if(frame.Width!=width||frame.Height!=height)throw new ArgumentException("Tamanho do quadro");int row=width*4;MediaFoundation.IBuffer buffer=null;MediaFoundation.ISample sample=null;
   try{
    MediaFoundation.Ok(MediaFoundation.MFCreateMemoryBuffer(row*height,out buffer),"Memória de vídeo insuficiente");IntPtr to;int max,length;MediaFoundation.Ok(buffer.Lock(out to,out max,out length),"Memória de vídeo recusada");
    try{var bits=frame.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);try{var line=new byte[row];for(int y=0;y<height;y++){Marshal.Copy(new IntPtr(bits.Scan0.ToInt64()+(long)y*bits.Stride),line,0,row);Marshal.Copy(line,0,new IntPtr(to.ToInt64()+(long)y*row),row);}}finally{frame.UnlockBits(bits);}}finally{buffer.Unlock();}
    MediaFoundation.Ok(buffer.SetCurrentLength(row*height),"Quadro recusado");MediaFoundation.Ok(MediaFoundation.MFCreateSample(out sample),"Quadro recusado");MediaFoundation.Ok(sample.AddBuffer(buffer),"Quadro recusado");
    long at=frames*10000000L/fps,next=(frames+1)*10000000L/fps;MediaFoundation.Ok(sample.SetSampleTime(at),"Quadro recusado");MediaFoundation.Ok(sample.SetSampleDuration(next-at),"Quadro recusado");MediaFoundation.Ok(writer.WriteSample(stream,sample),"Quadro não gravado");frames++;
   }finally{MediaFoundation.Free(sample);MediaFoundation.Free(buffer);}
  }
  public void Finish(){MediaFoundation.Ok(writer.Finish(),"MP4 não finalizado");}
  public void Dispose(){if(writer!=null){MediaFoundation.Free(writer);writer=null;}}
 }

 // Frames of a video file, in order. Create, use and dispose inside MediaFoundation.Run.
 sealed class VideoReader:IDisposable {
  MediaFoundation.ISourceReader reader;int width,height,stride,turn;Rectangle visible;Bitmap current,next;double nextAt;bool ended;public double Seconds,Shown;
  public VideoReader(string path){
   MediaFoundation.IAttributes options=MediaFoundation.Options();MediaFoundation.IMediaType rgb=null,native=null;
   try{
    var processing=MediaFoundation.VideoProcessing;MediaFoundation.Ok(options.SetUINT32(ref processing,1),"Leitor de vídeo não criado");
    const string unread="Este Windows não consegue abrir este vídeo. Use um MP4 com H.264";MediaFoundation.Ok(MediaFoundation.MFCreateSourceReaderFromURL(path,options,out reader),unread);reader.SetStreamSelection(MediaFoundation.AllStreams,false);MediaFoundation.Ok(reader.SetStreamSelection(MediaFoundation.FirstVideo,true),"O arquivo não tem vídeo");
    if(reader.GetNativeMediaType(MediaFoundation.FirstVideo,0,out native)>=0&&native!=null)turn=MediaFoundation.Get(native,MediaFoundation.Rotation,0);
    rgb=MediaFoundation.Type(MediaFoundation.Rgb32);MediaFoundation.Ok(reader.SetCurrentMediaType(MediaFoundation.FirstVideo,IntPtr.Zero,rgb),unread);Format();
    var key=MediaFoundation.Length;MediaFoundation.Variant value;if(reader.GetPresentationAttribute(MediaFoundation.Source,ref key,out value)>=0&&value.Number>0)Seconds=value.Number/1e7;Read();if(next==null)throw new VideoException("O vídeo não tem nenhum quadro legível");
   }catch{Dispose();throw;}finally{MediaFoundation.Free(options);MediaFoundation.Free(rgb);MediaFoundation.Free(native);}
  }
  void Format(){
   MediaFoundation.IMediaType t;MediaFoundation.Ok(reader.GetCurrentMediaType(MediaFoundation.FirstVideo,out t),"Formato do vídeo desconhecido");
   try{
    var key=MediaFoundation.FrameSize;long size;MediaFoundation.Ok(t.GetUINT64(ref key,out size),"Tamanho do vídeo desconhecido");width=(int)(size>>32);height=(int)size;if(width<2||height<2||(long)width*height>40000000)throw new VideoException("Tamanho de vídeo não suportado: "+width+" x "+height);
    // Without the attribute, RGB comes from the bottom line to the top, the old Windows bitmap order.
    stride=MediaFoundation.Get(t,MediaFoundation.Stride,0);if(stride==0&&MediaFoundation.MFGetStrideForBitmapInfoHeader(22,width,out stride)<0)stride=-width*4;
    // The decoder works with blocks of 16 pixels; this is the part that belongs to the picture.
    visible=new Rectangle(0,0,width,height);var area=new byte[16];int used;key=MediaFoundation.Aperture;if(t.GetBlob(ref key,area,16,out used)>=0&&used==16){var r=new Rectangle(BitConverter.ToInt16(area,2),BitConverter.ToInt16(area,6),BitConverter.ToInt32(area,8),BitConverter.ToInt32(area,12));if(r.Width>0&&r.Height>0&&visible.Contains(r))visible=r;}
   }finally{MediaFoundation.Free(t);}
  }
  // Reads until the next real frame. A null sample is a gap or the end, never a black picture.
  void Read(){
   for(int gap=0;gap<1000;gap++){
    int stream,flags;long time;MediaFoundation.ISample sample;MediaFoundation.Ok(reader.ReadSample(MediaFoundation.FirstVideo,0,out stream,out flags,out time,out sample),"Vídeo interrompido");
    try{if((flags&1)!=0)throw new VideoException("Vídeo interrompido");if((flags&0x20)!=0)Format();if(sample!=null){next=Picture(sample);nextAt=time/1e7;return;}if((flags&2)!=0){ended=true;return;}}finally{MediaFoundation.Free(sample);}
   }
   ended=true;
  }
  Bitmap Picture(MediaFoundation.ISample sample){
   MediaFoundation.IBuffer buffer;MediaFoundation.Ok(sample.ConvertToContiguousBuffer(out buffer),"Quadro ilegível");
   try{
    IntPtr data;int max,length;MediaFoundation.Ok(buffer.Lock(out data,out max,out length),"Quadro ilegível");
    try{
     int step=Math.Abs(stride);if(step<width*4||(long)step*height>length)throw new VideoException("Quadro com tamanho inesperado");var b=new Bitmap(visible.Width,visible.Height,PixelFormat.Format32bppRgb);var bits=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
     try{var line=new byte[b.Width*4];for(int y=0;y<b.Height;y++){int row=y+visible.Y;if(stride<0)row=height-1-row;Marshal.Copy(new IntPtr(data.ToInt64()+(long)row*step+visible.X*4),line,0,line.Length);Marshal.Copy(line,0,new IntPtr(bits.Scan0.ToInt64()+(long)y*bits.Stride),line.Length);}}finally{b.UnlockBits(bits);}
     if(turn==90)b.RotateFlip(RotateFlipType.Rotate90FlipNone);else if(turn==180)b.RotateFlip(RotateFlipType.Rotate180FlipNone);else if(turn==270)b.RotateFlip(RotateFlipType.Rotate270FlipNone);return b;
    }finally{buffer.Unlock();}
   }finally{MediaFoundation.Free(buffer);}
  }
  // Frame on the screen at this second. The time only moves forward. The picture belongs to the reader and lives until the next call.
  public Bitmap At(double second){
   while(!ended&&next!=null&&(current==null||nextAt<=second+1e-4)){if(current!=null)current.Dispose();current=next;Shown=nextAt;next=null;Read();}return current;
  }
  public bool Ended{get{return ended&&next==null;}}
  public void Rewind(){
   var none=Guid.Empty;var start=new MediaFoundation.Variant{Type=20,Number=0};MediaFoundation.Ok(reader.SetCurrentPosition(ref none,ref start),"O vídeo não pode ser repetido");if(next!=null)next.Dispose();if(current!=null)current.Dispose();next=current=null;ended=false;Read();
  }
  public void Dispose(){if(next!=null)next.Dispose();if(current!=null)current.Dispose();next=current=null;if(reader!=null){MediaFoundation.Free(reader);reader=null;}}
 }
}

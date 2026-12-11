using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
namespace FormulaSnip;
internal static class AssetBundle {
 internal static readonly Dictionary<string,string> Hashes=new(){["encoder_model.onnx"]="080a3f660f08bc9ebcacdd96e34be6b6400f8c7e62d7cd0dd8251badc37f610b",["decoder_model.onnx"]="917deb98e91a0453c5f234f58a0f32f9fb037de8527c7eb4ed394daf9e692f2a",["tokenizer.json"]="4ffbeb2143e6a38324bb6111b7a8109530d38a076a8439aa5777535f0a32758a"};
 internal static string Extract(string job){
  using var file=File.OpenRead(Environment.ProcessPath!);if(file.Length<16)throw new InvalidDataException("程序包不完整。");file.Seek(-16,SeekOrigin.End);using var reader=new BinaryReader(file,Encoding.UTF8,true);long size=reader.ReadInt64();if(Encoding.ASCII.GetString(reader.ReadBytes(8))!="FSNIP001"||size<=0||size>file.Length-16)throw new InvalidDataException("缺少内置公式模型，请重新下载完整exe。");
  using var segment=new FileSegment(file,file.Length-16-size,size);using var zip=new ZipArchive(segment,ZipArchiveMode.Read);string assets=Path.Combine(job,"model");Directory.CreateDirectory(assets);
  foreach(var pair in Hashes){var entry=zip.GetEntry(pair.Key)??throw new InvalidDataException("模型资源缺失。");if(entry.Length>100000000)throw new InvalidDataException("模型资源长度异常。");string path=Path.Combine(assets,pair.Key);using(var source=entry.Open())using(var target=File.Create(path))source.CopyTo(target);using var input=File.OpenRead(path);if(Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant()!=pair.Value)throw new InvalidDataException("模型资源校验失败，文件可能损坏。");}
  return assets;
 }
 sealed class FileSegment:Stream {
  readonly Stream file;readonly long start,length;long position;
  internal FileSegment(Stream file,long start,long length){this.file=file;this.start=start;this.length=length;}
  public override bool CanRead=>true;public override bool CanSeek=>true;public override bool CanWrite=>false;public override long Length=>length;public override long Position{get=>position;set{if(value<0||value>length)throw new IOException("无效的资源偏移。");position=value;}}
  public override int Read(byte[] buffer,int offset,int count){file.Position=start+position;int n=file.Read(buffer,offset,(int)Math.Min(count,length-position));position+=n;return n;}
  public override long Seek(long offset,SeekOrigin origin){Position=(origin==SeekOrigin.Begin?0:origin==SeekOrigin.Current?position:length)+offset;return position;}
  public override void Flush(){}public override void SetLength(long value)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
 }
}
internal static class Jobs {
 internal static string Create(){string p=Path.Combine(Path.GetTempPath(),"FormulaSnip-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(p);return p;}
 internal static bool Valid(string path){string p=Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);return string.Equals(Path.GetDirectoryName(p),Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)&&System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(p),"^FormulaSnip-[a-f0-9]{32}$")&&!new DirectoryInfo(p).Attributes.HasFlag(FileAttributes.ReparsePoint);}
 internal static void Delete(string path){if(!Directory.Exists(path)||!Valid(path))return;for(int i=0;i<4;i++){try{Directory.Delete(path,true);return;}catch(IOException){Thread.Sleep(60);}catch(UnauthorizedAccessException){Thread.Sleep(60);}}}
}

using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
namespace FormulaSnip;
internal static class FormulaText {
 internal static string Decode(IEnumerable<long> ids,string tokenizer){
  using var doc=JsonDocument.Parse(File.ReadAllBytes(tokenizer));var vocab=doc.RootElement.GetProperty("model").GetProperty("vocab").EnumerateObject().ToDictionary(x=>x.Value.GetInt32(),x=>x.Name);
  var bytes=new List<byte>();var alphabet=new List<int>();alphabet.AddRange(Enumerable.Range(33,94));alphabet.AddRange(Enumerable.Range(161,12));alphabet.AddRange(Enumerable.Range(174,82));var map=new Dictionary<char,byte>();for(int i=0;i<256;i++)if(alphabet.Contains(i))map[(char)i]=(byte)i;int n=0;for(int i=0;i<256;i++)if(!alphabet.Contains(i))map[(char)(256+n++)]=(byte)i;
  foreach(long id in ids){if(id==2)break;if(id==0||id==1||id==4)continue;if(id==3||!vocab.TryGetValue((int)id,out var token))throw new InvalidDataException("模型返回无法识别的符号，请重新框选更清晰的公式。");foreach(char c in token){if(!map.TryGetValue(c,out byte b))throw new InvalidDataException("模型词表格式异常。");bytes.Add(b);}}
  string text=new UTF8Encoding(false,true).GetString(bytes.ToArray()).Trim();if(string.IsNullOrWhiteSpace(text))throw new InvalidDataException("未识别出有效公式，请重新框选。");return text;
 }
}
internal static class FormulaOcr {
 internal static SessionOptions Options(){OrtEnv.Instance().DisableTelemetryEvents();return new(){IntraOpNumThreads=2,InterOpNumThreads=1,ExecutionMode=ExecutionMode.ORT_SEQUENTIAL,GraphOptimizationLevel=GraphOptimizationLevel.ORT_ENABLE_ALL,EnableCpuMemArena=false};}
 internal static object Describe(string assets){using var options=Options();using var e=new InferenceSession(Path.Combine(assets,"encoder_model.onnx"),options);using var d=new InferenceSession(Path.Combine(assets,"decoder_model.onnx"),options);return new{EncoderIn=e.InputMetadata.ToDictionary(x=>x.Key,x=>new{x.Value.Dimensions,Type=x.Value.ElementType.Name}),EncoderOut=e.OutputMetadata.ToDictionary(x=>x.Key,x=>x.Value.Dimensions),DecoderIn=d.InputMetadata.ToDictionary(x=>x.Key,x=>new{x.Value.Dimensions,Type=x.Value.ElementType.Name}),DecoderOut=d.OutputMetadata.ToDictionary(x=>x.Key,x=>x.Value.Dimensions)};}
 internal static DenseTensor<float> Pixels(string file){
  using var original=new Bitmap(file);if(original.Width<4||original.Height<4||(long)original.Width*original.Height>12000000)throw new InvalidDataException("选区尺寸不合适，请只框选一条或一组公式。");
  using var image=new Bitmap(384,384,PixelFormat.Format24bppRgb);using(var g=Graphics.FromImage(image)){g.Clear(Color.White);g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;using var edges=new ImageAttributes();edges.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);g.DrawImage(original,new Rectangle(0,0,384,384),0,0,original.Width,original.Height,GraphicsUnit.Pixel,edges);}
  var bits=image.LockBits(new Rectangle(0,0,384,384),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);var raw=new byte[bits.Stride*384];try{Marshal.Copy(bits.Scan0,raw,0,raw.Length);}finally{image.UnlockBits(bits);}
  // Match upstream DeiT resize + (pixel/255-0.5)/0.5, channel-first.
  var data=new float[3*384*384];byte min=255,max=0;double border=0;int borders=0;
  for(int y=0;y<384;y++)for(int x=0;x<384;x++){int k=y*bits.Stride+x*3;byte gray=(byte)((raw[k]+raw[k+1]+raw[k+2])/3);min=Math.Min(min,gray);max=Math.Max(max,gray);if(x<3||y<3||x>380||y>380){border+=gray;borders++;}}
  if(max-min<18)throw new InvalidDataException("选区过于空白或模糊，请重新框选清晰公式。");bool invert=border/borders<100;
  for(int y=0;y<384;y++)for(int x=0;x<384;x++)for(int c=0;c<3;c++){float value=raw[y*bits.Stride+x*3+2-c];if(invert)value=255-value;data[c*384*384+y*384+x]=value/127.5f-1;}
  return new DenseTensor<float>(data,new[]{1,3,384,384});
 }
 internal static string Recognize(string assets,string image){
  var deadline=System.Diagnostics.Stopwatch.StartNew();float[] hidden;int[] shape;using var options=Options();
  using(var encoder=new InferenceSession(Path.Combine(assets,"encoder_model.onnx"),options))using(var output=encoder.Run(new[]{NamedOnnxValue.CreateFromTensor("pixel_values",Pixels(image))})){var tensor=output.First().AsTensor<float>();shape=tensor.Dimensions.ToArray();hidden=tensor.ToArray();}
  using var decoder=new InferenceSession(Path.Combine(assets,"decoder_model.onnx"),options);var encoded=new DenseTensor<float>(hidden,shape);var ids=new List<long>{1};
  for(int step=0;step<512;step++){
   if(deadline.Elapsed.TotalSeconds>55)throw new TimeoutException("识别耗时过长，请缩小选区后重试。");
   var input=new List<NamedOnnxValue>();foreach(var name in decoder.InputMetadata.Keys){if(name=="input_ids")input.Add(NamedOnnxValue.CreateFromTensor(name,new DenseTensor<long>(ids.ToArray(),new[]{1,ids.Count})));else if(name=="encoder_hidden_states")input.Add(NamedOnnxValue.CreateFromTensor(name,encoded));else if(name=="attention_mask")input.Add(NamedOnnxValue.CreateFromTensor(name,new DenseTensor<long>(Enumerable.Repeat(1L,ids.Count).ToArray(),new[]{1,ids.Count})));else if(name=="encoder_attention_mask")input.Add(NamedOnnxValue.CreateFromTensor(name,new DenseTensor<long>(Enumerable.Repeat(1L,shape[1]).ToArray(),new[]{1,shape[1]})));else throw new InvalidDataException("模型输入不兼容："+name);}
   using var result=decoder.Run(input);var logits=result.First(x=>x.Name=="logits").AsTensor<float>();int last=logits.Dimensions[1]-1,vocab=logits.Dimensions[2],best=0;float highest=float.NegativeInfinity;for(int k=0;k<vocab;k++){float value=logits[0,last,k];if(value>highest){highest=value;best=k;}}
   if(best==2)return FormulaText.Decode(ids,Path.Combine(assets,"tokenizer.json"));ids.Add(best);
  }
  throw new InvalidDataException("公式过长或识别未收敛，请缩小选区后重试；未复制不完整结果。");
 }
}




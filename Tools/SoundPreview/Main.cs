using System; using System.Linq; using System.Threading.Tasks; using System.Collections.Concurrent; using Rewind.EditorTools;
class P { static void Main(){ System.IO.Directory.CreateDirectory("out"); var r=new ConcurrentDictionary<string,(SoundSynth.Sound s,string line)>();
 Parallel.ForEach(SoundSynth.All(), kv=>{ var s=kv.Value(); System.IO.File.WriteAllBytes("out/"+kv.Key+".wav",SoundSynth.ToWav(s));
  double sum=0,dc=0; float peak=0,step=0; for(int i=0;i<s.Left.Length;i++){ sum+=s.Left[i]*s.Left[i]; dc+=s.Left[i]; peak=Math.Max(peak,Math.Max(Math.Abs(s.Left[i]),Math.Abs(s.Right[i]))); if(i>0) step=Math.Max(step,Math.Abs(s.Left[i]-s.Left[i-1])); }
  float seam=Math.Abs(s.Left[0]-s.Left[^1]), end=Math.Abs(s.Left[^1]);
  r[kv.Key]=(s,$"{kv.Key,-14}{s.Left.Length/44100f,6:0.00}s peak {peak:0.00} rms {20*Math.Log10(Math.Sqrt(sum/s.Left.Length)),6:0.0} dB  dc {dc/s.Left.Length:0.0000}  {(s.Loops?$"seam {seam:0.000} (largest step {step:0.000})":$"tail {end:0.000}")}"); });
 foreach(var k in SoundSynth.All().Keys) Console.WriteLine(r[k].line);
 var L=new[]{"Music1_Pad","Music2_Clock","Music3_Arp","Music4_Bells"}.Select(k=>r[k].s.Left).ToArray(); float m=0; for(int i=0;i<L[0].Length;i++) m=Math.Max(m,Math.Abs(L.Sum(x=>x[i]))); Console.WriteLine($"all layers together peak {m:0.00}"); } }

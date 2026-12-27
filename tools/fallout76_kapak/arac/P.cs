using System.IO; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices; using System.Drawing.Drawing2D;
public static class Dds{
 static void C5(int v,int[] c){c[0]=(v>>11)*255/31;c[1]=((v>>5)&63)*255/63;c[2]=(v&31)*255/31;}
 public static byte[] Dec(byte[] t,int q,int w,int h,int sz){ var o=new byte[w*h*4]; var P=new int[4][]; for(int i=0;i<4;i++)P[i]=new int[3]; int of=sz==16?8:0;
  for(int by=0;by<Math.Max(1,h/4);by++)for(int bx=0;bx<Math.Max(1,w/4);bx++){ int p=q+(by*Math.Max(1,w/4)+bx)*sz+of; int a=t[p]|t[p+1]<<8,b=t[p+2]|t[p+3]<<8; uint ix=BitConverter.ToUInt32(t,p+4); C5(a,P[0]);C5(b,P[1]); for(int c=0;c<3;c++){ if(sz==16||a>b){P[2][c]=(2*P[0][c]+P[1][c])/3;P[3][c]=(P[0][c]+2*P[1][c])/3;}else{P[2][c]=(P[0][c]+P[1][c])/2;P[3][c]=0;} }
   for(int k=0;k<16;k++){int x=bx*4+(k&3),y=by*4+(k>>2); if(x>=w||y>=h)continue; var z=P[(ix>>(2*k))&3]; int d=(y*w+x)*4; o[d]=(byte)z[2];o[d+1]=(byte)z[1];o[d+2]=(byte)z[0];o[d+3]=255;} } return o;}
 public static Bitmap Bmp(byte[] d,int w,int h){var b=new Bitmap(w,h,PixelFormat.Format32bppArgb);var l=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);Marshal.Copy(d,0,l.Scan0,d.Length);b.UnlockBits(l);return b;}
 public static byte[] Px(Bitmap b){var l=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);var d=new byte[b.Width*b.Height*4];Marshal.Copy(l.Scan0,d,0,d.Length);b.UnlockBits(l);return d;}
 public static (int w,int h,int sz) Hd(byte[] t){int fmt=BitConverter.ToInt32(t,128);return (BitConverter.ToInt32(t,16),BitConverter.ToInt32(t,12),fmt==71||fmt==72?8:16);}
 public static Bitmap Load(string f){var t=File.ReadAllBytes(f);var (w,h,s)=Hd(t);return Bmp(Dec(t,148,w,h,s),w,h);}
 public static Bitmap Raw(string f){var t=File.ReadAllBytes(f);int w=BitConverter.ToInt32(t,0),h=BitConverter.ToInt32(t,4);return Bmp(Dec(t,8,w,h,w*h/2>=t.Length-8?8:16),w,h);}
}
public static class P{
 public static void Main(string[] a){
  string sp=Environment.GetEnvironmentVariable("SPD"),root=Environment.GetEnvironmentVariable("LOCALAPPDATA")+@"\AetherTranslatorTR\Performans\Fallout76\turkce\kapak\textures\props\comicsandmagazineshighres";
  if(a[0]=="yap"){ Boya.Run(sp,root,a.Skip(1).ToArray()); return; }
  if(a[0]=="bak"){ var F=Directory.GetFiles(sp+@"\kapakis\cikti","*.png").OrderBy(x=>x).ToArray(); for(int s=0;s<F.Length;s+=10){ using var o=new Bitmap(2000,1024); using var g=Graphics.FromImage(o); g.InterpolationMode=InterpolationMode.HighQualityBicubic; for(int i=0;i<10&&s+i<F.Length;i++){using var t=new Bitmap(F[s+i]); g.DrawImage(t,new Rectangle(i%5*400,i/5*512,400,512),new Rectangle(224,0,800,1024),GraphicsUnit.Pixel);} o.Save(sp+$@"\kapakis\bak{s/10:00}.png"); Console.WriteLine($"{s/10}: "+string.Join(" ",F.Skip(s).Take(10).Select(Path.GetFileNameWithoutExtension))); } return; }
  if(a[0]=="cift"){ var F=Directory.GetFiles(root,"*.dds",SearchOption.AllDirectories).OrderBy(x=>x).ToArray(); Directory.CreateDirectory(sp+@"\kapakis\cift");
   for(int s=0;s<F.Length;s+=5){ using var o=new Bitmap(2000,1024); using var g=Graphics.FromImage(o); g.InterpolationMode=InterpolationMode.HighQualityBicubic; var nm=new List<string>();
    for(int i=0;i<5&&s+i<F.Length;i++){ var n=Path.GetFileNameWithoutExtension(F[s+i]); nm.Add(n); using var t=Dds.Load(F[s+i]); g.DrawImage(t,new Rectangle(i*400,512,400,512),new Rectangle(t.Width*7/32,0,t.Width*25/32,t.Height),GraphicsUnit.Pixel); var r=sp+@"\kapakis\ing\"+n+".raw"; if(File.Exists(r)){using var e=Dds.Raw(r); g.DrawImage(e,new Rectangle(i*400,0,400,512),new Rectangle(e.Width*7/32,0,e.Width*25/32,e.Height),GraphicsUnit.Pixel);} }
    o.Save(sp+$@"\kapakis\cift\c{s/5:00}.png"); Console.WriteLine($"{s/5}: {string.Join(' ',nm)}"); } }
 }
}




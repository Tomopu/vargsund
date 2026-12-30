// 自動で遊ぶ試し運転。1人の体・持ち物・天気・出来事を、Core の本物の決まりで進め、30分ぶんの記録と、判断の間隔を出す。
// 戦いの勝ち負けは計算しない（当たり外れを決めつけないため）。感染者は「近くを通った」だけを数える。
// 使い方: run.sh から呼ぶ。引数: 目印の表、OLD（出来事と物作りを使わない人）か NEW、種（記録を出す人）
using System; using System.Collections.Generic; using System.IO; using System.Linq; using Vargsund.Core;
static class Trial{
 class M{public string T,K,S;public int Tier;public bool In;public double X,Z;}
 static LootPlace P(string k)=>k switch{"clothing"=>LootPlace.Wardrobe,"kitchen" or "food"=>LootPlace.Kitchen,"medical"=>LootPlace.Clinic,"military"=>LootPlace.QuarantineCamp,"hunting"=>LootPlace.Hut,"tool" or "fuel" or "wood"=>LootPlace.Sawmill,"fishing" or "fish" or "starter"=>LootPlace.Shore,_=>LootPlace.House};
 static ItemStack Roll(M m,int i,int seed){var d=new Random(unchecked(seed*397^i*7919));double c=m.K=="starter"?1:m.In?0.74+0.05*m.Tier:0.55+0.05*m.Tier;if(d.NextDouble()>c)return null;if(m.K=="berry"||m.K=="mushroom")return m.K=="berry"?new ItemStack{Id="berries",Count=d.Next(1,4)}:null;return Catalog.Roll(P(m.K),d);}
 static double Med(List<double> l){if(l.Count==0)return -1;l.Sort();return l[l.Count/2];}
 class Person{
  public Life L;public double X,Z,T;public List<double> Choices=new List<double>();public List<string> Log=new List<string>();public double Gun=-1,Made=-1,Boom=-1,Shiver=-1,Full=-1;public int MadeN;public Dictionary<string,int> Kinds=new Dictionary<string,int>();
  readonly Dictionary<string,double> last=new Dictionary<string,double>();
  public void Note(string s)=>Log.Add($"{(int)T/60,2}:{(int)T%60:00} {s}");
  public void Choice(string kind,string what,double rest=120){if(last.TryGetValue(kind,out var t)&&T-t<rest)return;last[kind]=T;Kinds.TryGetValue(kind,out int k);Kinds[kind]=k+1;Choices.Add(T/60);Note("【判断】"+what);}
 }
 static readonly string[] sky={"晴れ","曇り","雨","霧","嵐"};
 static Surroundings Air(Person p,bool indoors){var s=Skies.At(p.L.Seed,start,p.L.Body.SecondsAlive*24/(48*60));var(w,t,r)=s switch{Sky.Clear=>(.3f,1f,0f),Sky.Rain=>(.55f,-2f,.75f),Sky.Fog=>(.1f,-1f,0f),Sky.Storm=>(1f,-3f,1f),_=>(.38f,0f,0f)};float o=2.5f+(float)Math.Sin((p.L.ClockHours-9)/24*Math.PI*2)*3.5f+t;return new Surroundings{AirCelsius=indoors?o+4:o,Wind=indoors?.01f:w,Rain=indoors?0:r,Indoors=indoors,Insulation=p.L.Pack.Insulation};}
 static float start;
 static Person Play(List<M> loot,List<M> inf,List<M> starts,int seed,bool fresh,double end){
  var p=new Person();p.L=new Chronicle().Begin(seed);start=p.L.ClockHours;var st=starts[seed%starts.Count];p.X=st.X;p.Z=st.Z;var pack=p.L.Pack;var body=p.L.Body;var rnd=new Random(seed);var left=Enumerable.Range(0,loot.Count).ToList();var met=new HashSet<int>();var skyWas=Sky.Overcast;bool night=false,cold=false,ill=false;Happening ev=null;float next=Happenings.Wait(seed,0);
  void Pass(double sec,bool indoors,bool fire=false){for(double k=0;k<sec&&!body.Dead;k+=1){var a=Air(p,indoors);a.NearFire=fire;body.Tick(1,a);p.T+=1;p.L.ClockHours=(p.L.ClockHours+24f/(48*60))%24;
    var s=Skies.At(seed,start,body.SecondsAlive*24/(48*60));if(s!=skyWas){skyWas=s;p.Note("天気が変わる: "+sky[(int)s]);if(s==Sky.Rain||s==Sky.Storm)p.Choice("雨","雨が降り出す。屋根を探すか、濡れて進むか");}
    bool n=p.L.ClockHours<5.5f||p.L.ClockHours>20;if(n&&!night)p.Choice("夜","夜になる。眠るか、灯りで動くか");night=n;
    bool c=body.Temperature<35.5f;if(c&&!cold){if(p.Shiver<0)p.Shiver=p.T/60;p.Choice("体","震え始める。火か、服か、屋内か",60);}cold=c;bool i=body.Illnesses.Any(q=>q.Active);if(i&&!ill)p.Choice("体","体調が悪くなる。何が原因か、何を使うか",60);ill=i;
    if(fresh&&ev==null&&body.SecondsAlive>=next){ev=new Happening{Born=body.SecondsAlive,Kind=(int)Happenings.KindOf(seed,p.L.Happened.Count),Seed=seed*31+p.L.Happened.Count};p.L.Happened.Add(ev);double a2=rnd.NextDouble()*6.28,r=180+120*rnd.NextDouble();ev.X=(float)(p.X+Math.Cos(a2)*r);ev.Z=(float)(p.Z+Math.Sin(a2)*r);if(p.Boom<0)p.Boom=p.T/60;p.Note($"遠くで大きな音。{r:0}m 先に煙");p.Choice("出来事","煙を見に行くか、今の探索を続けるか");}
   }}
  void Walk(double x,double z){double d=Math.Sqrt((x-p.X)*(x-p.X)+(z-p.Z)*(z-p.Z))*1.25;Pass(d/2.9,false);p.X=x;p.Z=z;for(int i=0;i<inf.Count;i++)if(!met.Contains(i)&&Math.Sqrt(Math.Pow(x-inf[i].X,2)+Math.Pow(z-inf[i].Z,2))<20){met.Add(i);p.Choice("感染者","20m以内に感染者。避けるか、背後を取るか");}}
  void Get(ItemStack it,bool indoors){var ty=it.Type;string name=ty.Name;int n=it.Count;bool put=false;
    if(ty.Wears!=Slot.None&&(pack[ty.Wears]==null||pack[ty.Wears].Id.StartsWith("worn_")))put=pack.Equip(it);else if(ty.Kind==ItemKind.Gun||ty.Kind==ItemKind.Melee)foreach(var q in new[]{Slot.Hand,Slot.Back,Slot.Hip})if(pack[q]==null&&Inventory.Suits(ty,q)&&pack.Equip(it,q)){put=true;break;}
    if(!put){put=pack.Add(it)==0;if(!put){if(p.Full<0)p.Full=p.T/60;var junk=pack.Items.Where(i=>i.Type.Kind==ItemKind.Food).OrderByDescending(i=>i.Type.Size).FirstOrDefault();if(ty.Kind!=ItemKind.Food&&ty.Kind!=ItemKind.Drink&&pack.CountOf(ty.Id)==0){p.Choice("荷物",$"{name}が入らない。何を置いて行くか",180);if(junk!=null){pack.Items.Remove(junk);put=pack.Add(it)==0;}}}}
    if(put&&ty.Kind==ItemKind.Gun&&p.Gun<0){p.Gun=p.T/60;p.Note("銃を手に入れる: "+name);}}
  void Craft(bool indoors){
    if(!fresh)return;var roll=pack.Items.FirstOrDefault(i=>i.Id==Crafting.Cloth);if(roll==null)return;int uses=0;bool wood=pack.CountOf("firewood")>0,flask=pack.Items.Any(i=>i.Type.Kind==ItemKind.Drink&&i.Type.SealedUses==0&&i.Loaded>0);
    ItemStack worn=null;for(var s=Slot.Head;s<=Slot.Bag;s++)if(Crafting.CanMend(pack[s],pack)==Lack.None&&(worn==null||pack[s].Condition<worn.Condition))worn=pack[s];
    if(roll.Count>=2&&wood&&flask&&pack.CountOf("matches")>0)uses++;if(wood)uses++;if(worn!=null)uses++;if(uses>=2)p.Choice("布","布きれを、包帯・添え木・服の修理のどれに使うか",300);
    void Did(string w){p.MadeN++;if(p.Made<0)p.Made=p.T/60;p.Note("作る・直す: "+w);}
    if(worn!=null&&worn.Condition<.65f){Pass(10,indoors);if(Crafting.Mend(worn,pack))Did(worn.Type.Name+"を縫う");}
    if(pack.CountOf("splint")==0&&pack.CountOf("firewood")>1&&pack.CountOf("rag")>1){var r=Crafting.All.First(q=>q.Id=="splint");Pass(r.Seconds,indoors);var o=Crafting.Make(r,pack,default);if(o!=null){pack.Add(o);Did("添え木");}}}
  double fireRest=0;
  while(p.T<end&&!body.Dead){
    if(ev!=null&&!ev.Opened&&ev.Fresh(body.SecondsAlive)&&body.Health>60&&(seed%10)<7){ // 10人に7人は見に行く
      Walk(ev.X,ev.Z);p.Choice("現場",$"現場に着く。感染者 {ev.Gathered(body.SecondsAlive)}体。すぐ行くか、引き離すか、待つか",30);Pass(90,false);ev.Opened=true;foreach(var s in Happenings.Load((HappeningKind)ev.Kind,ev.Seed,ev.Fresh(body.SecondsAlive)))Get(s,false);p.Note("荷を開ける");ev=null;next=body.SecondsAlive+Happenings.Wait(seed,p.L.Happened.Count);continue;}
    if(ev!=null&&!ev.Fresh(body.SecondsAlive)){p.Note("煙が消える");ev=null;next=body.SecondsAlive+Happenings.Wait(seed,p.L.Happened.Count);}
    if(cold&&p.T>fireRest){fireRest=p.T+240;if(pack.CountOf("firewood")>0&&pack.CountOf("matches")>0&&Fire.Strike(pack,0,true,body.Wetness,rnd)){pack.Take("firewood",1);p.Note("火で暖まる");Pass(100,true,true);if(fresh){var r=Crafting.All.First(q=>q.Id=="bandage");var o=Crafting.Make(r,pack,new Bench{Fire=true});if(o!=null){pack.Add(o);p.MadeN++;if(p.Made<0)p.Made=p.T/60;p.Note("作る・直す: 布を煮て包帯");}}}else{p.Note("屋内で休む");Pass(120,true);}}
    if(body.Water<35){var d=pack.Items.FirstOrDefault(i=>i.Type.Kind==ItemKind.Drink&&i.Loaded>0);if(d!=null)pack.Consume(d,body,rnd);}if(body.Food<40){var f=pack.Items.FirstOrDefault(i=>i.Type.Kind==ItemKind.Food&&!i.Type.Raw&&!i.Spoiled);if(f!=null)pack.Consume(f,body,rnd);}
    if(left.Count==0)break;int b=left.OrderBy(i=>Math.Sqrt(Math.Pow(p.X-loot[i].X,2)+Math.Pow(p.Z-loot[i].Z,2))-(loot[i].In?15:0)).First();left.Remove(b);var m=loot[b];Walk(m.X,m.Z);var it=Roll(m,b,seed);Pass(m.In?11:7,m.In);if(it!=null)Get(it,m.In);Craft(m.In);}
  return p;}
 static void Main(string[] a){Console.OutputEncoding=new System.Text.UTF8Encoding(false);
  var all=File.ReadAllLines(a[0]).Select(l=>l.Split('\t')).Select(c=>new M{T=c[0],K=c[1],S=c[2],Tier=int.Parse(c[3]),In=c[4]=="1",X=double.Parse(c[5]),Z=double.Parse(c[7])}).ToList();var loot=all.Where(m=>m.T=="Loot").ToList();loot.AddRange(loot.Where(m=>m.In&&m.K!="starter").ToList());var inf=all.Where(m=>m.T=="Infected").ToList();var starts=all.Where(m=>m.T=="PlayerStart").ToList();
  bool fresh=a[1]=="NEW";int N=300;double end=a.Length>3?double.Parse(a[3])*60:1800;var ps=Enumerable.Range(1,N).Select(s=>Play(loot,inf,starts,s,fresh,end)).ToList();
  var gaps=new List<double>();var longest=new List<double>();foreach(var p in ps){double w=0,mx=0;foreach(var c in p.Choices.Concat(new[]{end/60})){gaps.Add(c-w);mx=Math.Max(mx,c-w);w=c;}longest.Add(mx);}
  string Q(Func<Person,double> f){var l=ps.Select(f).Where(v=>v>=0).ToList();return $"{100.0*l.Count/N:0}%の人、中央値 {Med(l):0}分";}
  Console.WriteLine($"[{(fresh?"出来事と物作りあり":"出来事と物作りなし")}] {end/60:0}分 × {N}人");Console.WriteLine($"判断 1人あたり {ps.Average(p=>p.Choices.Count):0.0}回、間隔の中央値 {Med(gaps):0.0}分、一番長い空き 中央値 {Med(longest):0.0}分");Console.WriteLine($"震え始め {Q(p=>p.Shiver)} / 銃 {Q(p=>p.Gun)} / 初めて作る {Q(p=>p.Made)}（1人 {ps.Average(p=>p.MadeN):0.0}回） / 出来事に気づく {Q(p=>p.Boom)} / 鞄が一杯 {Q(p=>p.Full)} / 死亡 {ps.Count(p=>p.L.Body.Dead)}人");
  Console.WriteLine("内訳（1人あたり） "+string.Join("  ",ps.SelectMany(p=>p.Kinds).GroupBy(k=>k.Key).OrderByDescending(g=>g.Sum(k=>k.Value)).Select(g=>$"{g.Key} {g.Sum(k=>k.Value)/(double)N:0.0}")));
  if(a.Length>2&&a[2]!="-"){var p=ps[int.Parse(a[2])-1];Console.WriteLine($"--- {a[2]}番の人の記録");foreach(var l in p.Log)Console.WriteLine(l);}
 }}

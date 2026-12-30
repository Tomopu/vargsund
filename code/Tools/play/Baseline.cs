// 近い置き場から順に、戦わず迷わず拾って回る60分を300人ぶん計算する。人の遊びより速いので、時刻は「いちばん早い場合」と読む。
// WorldLink.Roll と PlaceOf の写しを含む。向こうを変えたら、ここも直す。
using System; using System.Collections.Generic; using System.IO; using System.Linq; using Vargsund.Core;
class M{public string T,K,S;public int Tier;public bool In;public double X,Y,Z;}
static class Base{
 static LootPlace P(string k)=>k switch{"clothing"=>LootPlace.Wardrobe,"kitchen" or "food"=>LootPlace.Kitchen,"medical"=>LootPlace.Clinic,"military"=>LootPlace.QuarantineCamp,"hunting"=>LootPlace.Hut,"tool" or "fuel" or "wood"=>LootPlace.Sawmill,"fishing" or "fish" or "starter"=>LootPlace.Shore,_=>LootPlace.House};
 static ItemStack Roll(M m,int i,int seed){var d=new Random(unchecked(seed*397^i*7919));double c=m.K=="starter"?1:m.In?0.74+0.05*m.Tier:0.55+0.05*m.Tier;if(d.NextDouble()>c)return null;if(m.K=="berry"||m.K=="mushroom")return m.K=="berry"?new ItemStack{Id="berries",Count=d.Next(1,4)}:null;return Catalog.Roll(P(m.K),d);}
 static double D(double x,double z,M b)=>Math.Sqrt((x-b.X)*(x-b.X)+(z-b.Z)*(z-b.Z));
 static double Med(List<double> l){if(l.Count==0)return -1;l.Sort();return l[l.Count/2];}
 static void Main(string[] a){Console.OutputEncoding=System.Text.Encoding.UTF8;
  var all=File.ReadAllLines(a[0]).Select(l=>l.Split('\t')).Select(c=>new M{T=c[0],K=c[1],S=c[2],Tier=int.Parse(c[3]),In=c[4]=="1",X=double.Parse(c[5]),Y=double.Parse(c[6]),Z=double.Parse(c[7])}).ToList();
  var loot=all.Where(m=>m.T=="Loot").ToList(); loot.AddRange(loot.Where(m=>m.In&&m.K!="starter").ToList()); var inf=all.Where(m=>m.T=="Infected").ToList(); var starts=all.Where(m=>m.T=="PlayerStart").ToList();
  int N=300; string[] keys={"食べ物","飲み物","マッチ","刃物・棒","銃","銃と合う弾","背負い袋","上着","包帯","抗菌薬","地図"}; var first=keys.ToDictionary(k=>k,k=>new List<double>());
  var perMin=new double[60];var enc=new double[60];var fresh=new double[60];var full=new List<double>();var kinds=new double[60];var dry=new List<double>();var leftover=new double[60]; var done=new List<double>();double dist=0,rest=0,room=0;double fEnd=0,wEnd=0,foodCarried=0;
  for(int s=1;s<=N;s++){
   var bk=new Chronicle();var life=bk.Begin(s);var pack=life.Pack;var st=starts[s%starts.Count];double x=st.X,z=st.Z,t=0;var rnd=new Random(s);
   var left=Enumerable.Range(0,loot.Count).ToList();var met=new HashSet<int>();var got=new Dictionary<string,double>();var seen=new HashSet<string>();var ammo=new HashSet<string>();var guns=new HashSet<string>();double lastGood=0,gap=0;bool f=false;
   void Got(string k){if(!got.ContainsKey(k)){got[k]=t/60;first[k].Add(t/60);}}
   while(t<3600&&left.Count>0){
    int b=left.OrderBy(i=>D(x,z,loot[i])-(loot[i].In?15:0)).First();left.Remove(b);var m=loot[b];double d=D(x,z,m)*1.25;double move=d/2.9;t+=move;var env=new Surroundings{AirCelsius=5,Wind=.35f,Insulation=pack.Insulation,Indoors=m.In};life.Body.Tick((float)move,env);x=m.X;z=m.Z;
    for(int i=0;i<inf.Count;i++)if(!met.Contains(i)&&D(x,z,inf[i])<20){met.Add(i);if(t<3600)enc[(int)(t/60)]++;}
    var it=Roll(m,b,s);if(it==null)continue;t+=m.In?6:3;if(t>=3600)break;int mi=(int)(t/60);perMin[mi]++;
    var ty=it.Type;bool isNew=seen.Add(it.Id);if(isNew){fresh[mi]++;gap=Math.Max(gap,t-lastGood);lastGood=t;}
    if(ty.Kind==ItemKind.Food)Got("食べ物");if(ty.Kind==ItemKind.Drink)Got("飲み物");if(it.Id=="matches")Got("マッチ");if(ty.Kind==ItemKind.Melee)Got("刃物・棒");if(ty.Kind==ItemKind.Gun)Got("銃");if(it.Id=="canvas_bag")Got("背負い袋");if(ty.Wears==Slot.Coat)Got("上着");if(it.Id=="bandage")Got("包帯");if(it.Id.StartsWith("antibiotic"))Got("抗菌薬");if(it.Id=="map")Got("地図");
    bool worn=ty.Wears!=Slot.None&&(pack[ty.Wears]==null||pack[ty.Wears].Id.StartsWith("worn_"))&&pack.Equip(it);
    if(!worn){if((ty.Kind==ItemKind.Gun||ty.Kind==ItemKind.Melee)&&new[]{Slot.Hand,Slot.Back,Slot.Hip}.Any(q=>pack[q]==null&&Inventory.Suits(ty,q)&&pack.Equip(it,q))){}else if(pack.Add(it)>0&&!f){f=true;full.Add(t/60);}}
    if(ty.Kind==ItemKind.Ammo)ammo.Add(it.Id);if(ty.Kind==ItemKind.Gun)guns.Add(ty.AmmoId);if(guns.Overlaps(ammo))Got("銃と合う弾");//,pack.Back,pack.Hip}.Concat(pack.Items).Where(q=>q!=null&&q.Type.Kind==ItemKind.Gun))if(pack.CountOf(g.Type.AmmoId)>0)Got("銃と合う弾");
   }
   dry.Add(gap/60);if(left.Count==0)done.Add(t/60);dist+=pack.Used;rest+=left.Count;room+=pack.Room;fEnd+=life.Body.Food;wEnd+=life.Body.Water;foodCarried+=pack.Items.Where(i=>i.Type.Kind==ItemKind.Food).Sum(i=>i.Type.Food*i.Count);
  }
  foreach(var k in keys)Console.WriteLine($"{k}\t60分以内 {100.0*first[k].Count/N:F0}%\t見つけた人の中央値 {Med(first[k]):F0}分");
  Console.WriteLine($"鞄が一杯 {100.0*full.Count/N:F0}% 中央値 {Med(full):F0}分; 初めて見る品が途切れる最長 中央値 {Med(dry):F1}分; 60分後 飲まず食わずで 満腹{fEnd/N:F0} 水分{wEnd/N:F0}; 鞄の食料 満腹{foodCarried/N:F0}ぶん");
  Console.WriteLine($"置き場 {loot.Count} のうち60分後の残り {rest/N:F0}; 全部回り終えた割合 {100.0*done.Count/N:F0}% 中央値 {Med(done):F0}分; 鞄 {dist/N:F0}/{room/N:F0}マス");
  foreach(var g in loot.Select((m,i)=>(m,i)).GroupBy(q=>q.m.S)){double gun=0,food=0,med=0,n=0;for(int s=1;s<=N;s++){bool h=false;foreach(var(m,i)in g){var it=Roll(m,i,s);if(it==null)continue;n++;if(it.Type.Kind==ItemKind.Gun)h=true;if(it.Type.Kind==ItemKind.Food)food++;if(it.Type.Kind==ItemKind.Medicine&&it.Id!="rag")med++;}if(h)gun++;}Console.WriteLine($"{g.Key}: 品 {n/N:F0} 食料 {food/N:F1} 薬 {med/N:F1} 銃が1丁以上 {100*gun/N:F0}%");}
  for(int i=0;i<60;i+=10)Console.WriteLine($"{i}-{i+10}分 拾う {perMin.Skip(i).Take(10).Sum()/N:F1} 初めての品 {fresh.Skip(i).Take(10).Sum()/N:F1} 20m以内に入る感染者の持ち場 {enc.Skip(i).Take(10).Sum()/N:F1}");
 }}

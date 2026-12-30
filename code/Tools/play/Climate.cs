// 天気と服ごとに、体温が60分でどうなるかを計算する。
using System;using Vargsund.Core;
static class T{static void Main(){Console.OutputEncoding=System.Text.Encoding.UTF8;
 foreach(var(n,air,wind,rain,ins,ind)in new[]{("曇り昼 漂着の服",5f,.38f,0f,.17f,false),("曇り昼 上着",5f,.38f,0f,.6f,false),("雨の昼 上着",3f,.55f,.75f,.6f,false),("晴れ夜 上着",-1f,.3f,0f,.6f,false),("雨の夜 上着",-3f,.55f,.75f,.6f,false),("嵐の夜 上着",-4f,.9f,1f,.6f,false),("雨の夜 屋内",1f,.01f,0f,.6f,true)}){
  var b=new Survivor{Food=80,Water=80,Wetness=.6f};var s=new Surroundings{AirCelsius=air,Wind=wind,Rain=rain,Insulation=ins,Indoors=ind};float t35=-1;for(int i=1;i<=3600&&!b.Dead;i++){b.Tick(1,s);if(t35<0&&b.Temperature<35.5f)t35=i/60f;if(i==600||i==1800)Console.Write($"{i/60}分 {b.Temperature:F1} ");}
  Console.WriteLine($"| {n}: 60分 {b.Temperature:F1}度 震え始め {(t35<0?"なし":t35.ToString("F0")+"分")} 病気 {b.Illnesses.Count} 死 {b.Dead}");}
 var c=new Survivor{Food=55,Water=55};float f=0,w=0;for(int i=1;i<=9000;i++){c.Tick(1,new Surroundings{AirCelsius=12});if(f==0&&c.Food<=0)f=i/60f;if(w==0&&c.Water<=0)w=i/60f;if(c.Dead){Console.WriteLine($"何も口にしないで死ぬまで {i/60}分");break;}}Console.WriteLine($"満腹が0 {f:F0}分 水分が0 {w:F0}分");}}

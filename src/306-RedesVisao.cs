using System;
using System.Collections.Generic;
using System.Linq;

namespace BNBIntelligence {
 // Which networks the screens show. It only chooses what is seen: no network is turned on or off here, and the engine of BNB Chain does not read it.
 public static class NetScope {
  public const string Everything="todas";public static readonly string[] Keys=new[]{Everything,Chains.Bsc}.Concat(StudiesP2.Networks).ToArray();
  // The pages that follow the choice. Redes and Replay have their own.
  public static readonly string[] Pages={"Pulse","Descobrir","Investigador","Narrativas","Portfólio","Agente","Laboratório","Diagnósticos","Configurações"};
  static string now=Chains.Bsc;public static string Shown{get{return now;}}
  public static void Set(string key){now=Array.IndexOf(Keys,key)>=0?key:Chains.Bsc;}
  public static bool Has(string chain){return now==Everything||now==chain;}
  public static string Title(string key){return key==Everything?"Todas as redes":Chains.Find(key).Name;}
  public static string Coin(string chain){return Chains.Find(chain).Coin;}
 }

 // One simulated wallet, of any network, as the screens show it. Null = not known now, and then no sum hides it.
 public sealed class NetPurse {
  public string Key,Chain,Name,State,Why,Cohort;public bool Auto,Old,Trouble,Working,Unread;public double Start,Limit,Entry;public double? Cash,Exposure,Equity,Realized,Open,Today,Draw,Costs,RoundTrip,Coin;
  public int Held,Places,Priced,Closed,Wins;public NetPoint[] Results=new NetPoint[0];
  // A count of a wallet that was not read is unknown, and not zero.
  public string Count(int n){return Unread?Fmt.None:n.ToString();}
  public double? WinRate{get{return Closed==0?(double?)null:100.0*Wins/Closed;}}public double? Total{get{return Realized+Open;}}public double? TotalPct{get{return Start>0?Total/Start*100:null;}}
  // In the coin of the network, by its price of now. It is another unit for the same number, and not what the wallet holds.
  public double? InCoin(double? usd){return Coin>0?usd/Coin:null;}
 }
 public struct NetPoint {public DateTime At;public double Usd;public NetPoint(DateTime at,double usd){At=at;Usd=usd;}}

 // Several wallets together. Each one has its own virtual money, so what is added is the result and what is at risk. The capitals are only the base of the percentages,
 // and their sum is never shown as a balance nor as growth.
 public sealed class NetSum {
  public int Wallets,Held,Places,Priced,Closed,Wins,Unknown,Unread;public double Reference,Limit;public double? Cash,Equity,Exposure,Realized,Open,Today,Costs,ResultPct,FallUsd,FallPct,WorstUsd,WorstPct;public string[] Missing=new string[0];
  public double? WinRate{get{return Closed==0||Unread>0?(double?)null:100.0*Wins/Closed;}}public string Count(int n){return Unread>0?Fmt.None:n.ToString();}
  static double? Add(IEnumerable<double?> all){double v=0;foreach(var x in all){if(!x.HasValue)return null;v+=x.Value;}return v;}
  public static NetSum Of(IEnumerable<NetPurse> lines){
   var a=lines.ToArray();var s=new NetSum{Wallets=a.Length,Held=a.Sum(x=>x.Held),Places=a.Sum(x=>x.Places),Priced=a.Sum(x=>x.Priced),Closed=a.Sum(x=>x.Closed),Wins=a.Sum(x=>x.Wins),Reference=a.Sum(x=>x.Start),Exposure=Add(a.Select(x=>x.Exposure)),Unread=a.Count(x=>x.Unread),Limit=a.Where(x=>!x.Old).Sum(x=>x.Limit)};if(a.Length==0)return s;
   if(s.Unread==0){s.Cash=Add(a.Select(x=>x.Cash));s.Equity=Add(a.Select(x=>x.Equity));}
   s.Missing=a.Where(x=>!x.Realized.HasValue||!x.Open.HasValue).Select(x=>x.Name).ToArray();s.Unknown=s.Missing.Length;s.Realized=Add(a.Select(x=>x.Realized));s.Open=Add(a.Select(x=>x.Open));s.Today=Add(a.Select(x=>x.Today));s.Costs=Add(a.Select(x=>x.Costs));if(s.Reference>0)s.ResultPct=(s.Realized+s.Open)/s.Reference*100;
   // The falls follow the results in the order in which they really happened, over the capital of reference of all of them.
   double sum=0,top=0,worst=0,worstBase=s.Reference;foreach(var p in a.SelectMany(x=>x.Results).OrderBy(x=>x.At)){sum+=p.Usd;top=Math.Max(top,sum);if(top-sum>worst){worst=top-sum;worstBase=s.Reference+top;}}
   if(s.Unread>0)return s;s.WorstUsd=worst;s.WorstPct=worstBase>0?(double?)(worst/worstBase*100):null;if(s.Open.HasValue){double now=sum+s.Open.Value;s.FallUsd=Math.Max(0,Math.Max(top,now)-now);s.FallPct=s.Reference>0?s.FallUsd/(s.Reference+top)*100:null;}return s;
  }
  // What was paid to trade: everything between the price on the screen and the money that left or came back. The deposit that returns in a sale is not a cost, and the one of what is still open neither.
  // A token that nobody could sell gave nothing back: that is a loss, which is in the result, and not the price of trading.
  public static double? Paid(IEnumerable<NetPosition> bought,IEnumerable<NetSale> sales,IEnumerable<NetPosition> open){double v=-open.Sum(p=>p.Deposit);foreach(var p in bought){if(!(p.EntryPrice>0)||!(p.Bought>0))return null;v+=p.Spent-p.Bought*p.EntryPrice;}foreach(var s in sales)if(s.Price>0&&s.Received>0)v+=s.Tokens*s.Price-s.Received;return v;}
 }
}

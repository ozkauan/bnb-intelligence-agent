using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // One simulated wallet as it was at the click. Nothing here is calculated in another way than in the screens: BNB by BookStats, the other networks by what their wallets recorded.
 internal sealed class CardPurse {
  public string Key,Chain,Name;public bool Agent,Unread;public double? Capital,Open;
  // Isolated = cost of what is in quarantine. In the screens of one BNB wallet it stays out of the open result, and in the ones of the networks it counts as lost. The cards follow both.
  public double Isolated;public int Quarantined;public List<LedgerPosition> Book;public NetPosition[] Deals=new NetPosition[0];public NetSale[] Sales=new NetSale[0];
  public BookStats In(Period when){
   if(Book!=null)return BookStats.Of(Book,when);var r=new BookStats();foreach(var p in Deals)if(when.Has(p.Opened)){r.Buys++;r.Bought+=p.Spent;}
   foreach(var s in Sales){if(!when.Has(s.At))continue;r.Sells++;r.Sold+=s.Received;r.Realized+=s.Pnl;if(!s.Last)continue;if(!s.TotalPnl.HasValue){r.Unknown++;continue;}r.Closed++;r.NetClosed+=s.TotalPnl.Value;if(s.TotalPnl>0)r.Wins++;else if(s.TotalPnl<0)r.Losses++;else r.Even++;}return r;
  }
 }

 // The totals that a card can show: of one wallet, of one network or of all of them, by day, week, month or everything. Read once, at the click.
 internal sealed class CardBoard {
  public const string Everything="todas",Network="rede:";public static readonly string[] Spans={"Tela","Dia","Semana","Mês","Geral"};
  static readonly CultureInfo Br=CultureInfo.GetCultureInfo("pt-BR");
  public DateTime Taken;public List<CardPurse> Purses=new List<CardPurse>();
  // Screen = the card with the period and the filters of the page that opened the editor, when it has them. Home = the wallet of that page.
  public CardData Screen;public string Home,Scope,Span="Geral";public DateTime Day;
  public string[] Scopes{get{
   var l=new List<string>();foreach(var p in Purses)if(p.Chain==Chains.Bsc||Purses.Count(x=>x.Chain==p.Chain)>1)l.Add(p.Key);foreach(var c in Purses.Select(p=>p.Chain).Distinct())l.Add(Network+c);if(Purses.Select(p=>p.Chain).Distinct().Count()>1)l.Add(Everything);return l.ToArray();
  }}
  public string Label(string scope){if(scope==Everything)return "Todas as redes";if(scope.StartsWith(Network,StringComparison.Ordinal))return "Rede "+Chains.Find(scope.Substring(Network.Length)).Name;var p=Purses.First(x=>x.Key==scope);return "Carteira "+(p.Name.StartsWith("Carteira ",StringComparison.Ordinal)?p.Name.Substring(9):p.Name);}
  CardPurse[] Of(string scope){return scope==Everything?Purses.Where(Counted).ToArray():scope.StartsWith(Network,StringComparison.Ordinal)?Purses.Where(p=>p.Chain==scope.Substring(Network.Length)&&Counted(p)).ToArray():Purses.Where(p=>p.Key==scope).ToArray();}
  // The pages of the networks add the wallets that the agent uses. The old ones of BNB are experiments apart.
  static bool Counted(CardPurse p){return p.Chain!=Chains.Bsc||p.Agent;}
  public bool OnScreen{get{return Span=="Tela"&&Screen!=null;}}
  public DateTime First{get{var d=Day.Date;return Span=="Dia"?d:Span=="Semana"?d.AddDays(-(((int)d.DayOfWeek+6)%7)):Span=="Mês"?new DateTime(d.Year,d.Month,1):DateTime.MinValue;}}
  public DateTime Last{get{var f=First;return Span=="Dia"?f:Span=="Semana"?f.AddDays(6):Span=="Mês"?f.AddMonths(1).AddDays(-1):DateTime.MaxValue;}}
  public bool Steps{get{return Span=="Dia"||Span=="Semana"||Span=="Mês";}}
  public bool HasNext{get{return Steps&&Last<Taken.ToLocalTime().Date;}}
  public void Step(int way){if(!Steps||way>0&&!HasNext)return;Day=Span=="Mês"?First.AddMonths(way):First.AddDays(way*(Span=="Semana"?7:1));}
  public string Days{get{
   if(!Steps)return "Todo o período";var today=Taken.ToLocalTime().Date;var f=First;if(Span=="Dia")return (f==today?"Hoje, ":f==today.AddDays(-1)?"Ontem, ":"")+f.ToString("dd/MM/yyyy");if(Span=="Semana")return f.ToString("dd/MM")+" a "+Last.ToString("dd/MM/yyyy");string m=f.ToString("MMMM 'de' yyyy",Br);return char.ToUpper(m[0],Br)+m.Substring(1);
  }}
  public CardData Card(){
   if(OnScreen)return Screen.Copy();var set=Of(Scope);bool one=set.Length==1&&!Scope.StartsWith(Network,StringComparison.Ordinal)&&Scope!=Everything;bool current=!Steps;var when=Steps?Period.Days(First,Last):Period.All;
   var g=new GeneralResult{Title=Span=="Dia"?"PnL diário":Span=="Semana"?"PnL semanal":Span=="Mês"?"PnL mensal":"PnL geral",Period="Todo o período",Days=Days,Current=current,Wallets=set.Length};double? realized=0,open=0,capital=0;int buys=0,sells=0;var missing=new List<string>();var dark=new List<string>();
   foreach(var p in set){
    var s=p.In(when);g.Closed+=s.Closed;g.Wins+=s.Wins;g.UnknownSales+=s.UnknownSales;buys+=s.Buys;sells+=s.Sells;if(p.Unread)missing.Add(p.Name);else if(current&&!p.Open.HasValue)dark.Add(p.Name);realized+=p.Unread||s.UnknownSales>0?(double?)null:s.Realized;open+=one?p.Open:p.Open-p.Isolated;capital+=p.Capital;if(current)g.Quarantined+=p.Quarantined;
   }
   if(set.Length==0)realized=open=capital=null;g.Realized=realized;g.Unrealized=current?open:null;g.Capital=capital;g.LostQuarantine=!one;g.Missing=missing.Count==0?null:string.Join(", ",missing);g.Unpriced=dark.Count==0?null:string.Join(", ",dark);var nets=set.Select(p=>p.Chain).Distinct().ToArray();
   g.Scope=Scope==Everything?Together(nets.Select(c=>Chains.Find(c).Name).ToArray()):one?(set[0].Chain==Chains.Bsc?Label(Scope)+", BNB Chain":Label(Scope)):Label(Scope);
   var end=Steps?when.To:Taken;return new CardData{Symbol="Geral",Wallet=Label(Scope),Network=nets.Length>1?nets.Length+" redes":nets.Length==1?Chains.Find(nets[0]).Name:Fmt.None,Buys=buys,Sells=sells,Taken=Taken,To=end<Taken?end:(DateTime?)null,Net=g.Total,General=g};
  }
  static string Together(string[] names){return names.Length<2?string.Join("",names):string.Join(", ",names.Take(names.Length-1))+" e "+names[names.Length-1];}
 }

 public partial class MainForm {
  // The wallets of the three networks, frozen. Only reads.
  internal CardBoard Board(CardData screen,string scope){
   var b=new CardBoard{Taken=DateTime.UtcNow,Screen=screen,Day=DateTime.Now.Date,Scope=scope};var agent=ActiveBookNames();
   foreach(var x in books){
    var book=x.Value;if(!agent.Contains(x.Key)&&x.Key!=BookName()&&book.History.Count+book.Positions.Count==0)continue;var w=Wallet(x.Key);
    // Without a wallet that adds up since its first dollar there is no base for a percentage.
    b.Purses.Add(new CardPurse{Key="bsc|"+x.Key,Chain=Chains.Bsc,Name=Names.Label(x.Key),Agent=agent.Contains(x.Key),Capital=book.Legacy!=null||BookIssue(book,InitialCash(x.Key))!=null?(double?)null:InitialCash(x.Key),Open=w.OpenPnl,Isolated=w.Isolated,Quarantined=book.Positions.Count(p=>{var m=RiskValue(p);return m.HasValue&&m.Value==0&&Isolated(p)&&!MarkValue(p).HasValue;}),Book=Ledger.Build(book)});
   }
   if(desks!=null)foreach(var d in desks){
    var v=d.Trader.View();double cost=v.Held.Sum(h=>h.Position.Cost);b.Purses.Add(new CardPurse{Key=d.Trader.Book.Folder,Chain=v.Chain,Name=v.Name,Agent=!d.Old,Unread=v.Unread,Capital=v.Start>0?(double?)v.Start:null,Open=v.Equity.HasValue?v.Equity-v.Cash-cost:null,Quarantined=v.Held.Count(h=>h.Isolated),Deals=d.Trader.Deals(),Sales=v.Sales});
   }
   if(b.Scope==null||!b.Scopes.Contains(b.Scope))b.Scope=b.Scopes.Contains("bsc|"+BookName())?"bsc|"+BookName():b.Scopes.FirstOrDefault();b.Home=b.Scope;if(screen!=null)b.Span="Tela";return b;
  }

  // One position of Solana or Ethereum. Every number is the one that the wallet of the network recorded, or the exit that it estimates now.
  // The wallet does not count a price of more than a minute ago, and the card does not either: the result is then unknown. What it says is the time of the price, and not the one of the click.
  const int HeldPriceSeconds=60;
  internal static CardData NetCard(string chain,string wallet,NetHeld h,DateTime now){
   var p=h.Position;bool fresh=h.Net.HasValue&&Math.Abs((now-h.PriceAt).TotalSeconds)<=HeldPriceSeconds;double? sold=fresh?p.Proceeds+h.Net:null;return new CardData{Symbol=p.Symbol,Address=p.Address,Strategy=p.Strategy,Wallet=wallet,Network=Chains.Find(chain).Name,Open=true,Bought=p.Spent,Sold=sold,Net=sold-p.Spent,Percent=fresh?h.WholePct:null,PricedAt=fresh?(DateTime?)h.PriceAt:null,Minutes=Math.Max(0,(now-p.Opened).TotalMinutes),Buys=1,From=p.Opened,Taken=now};
  }
  internal static CardData NetCard(string chain,string wallet,NetSale last,NetPosition bought,NetSale[] all,DateTime now){
   var sales=all.Where(s=>s.PositionId==last.PositionId).ToArray();double? spent=bought==null?(double?)null:bought.Spent;return new CardData{Symbol=last.Symbol,Address=last.Address,Strategy=bought==null?Fmt.None:bought.Strategy,Wallet=wallet,Network=Chains.Find(chain).Name,Bought=spent,Sold=sales.Sum(s=>s.Received),Net=last.TotalPnl,Percent=last.TotalPct,Minutes=last.Minutes,Buys=1,Sells=sales.Length,From=bought==null?(DateTime?)null:bought.Opened,To=last.At,Taken=now};
  }
  // The wallet goes with the position: two wallets of the same network may hold the same token.
  internal static string HeldKey(DeskWork d,NetPosition p){return "n"+d.Trader.Book.Folder+"|"+p.Id;}
  internal CardData HeldCard(string key){
   foreach(var d in desks){var v=d.Trader.View();var h=v.Held.FirstOrDefault(x=>HeldKey(d,x.Position)==key);if(h!=null){var c=NetCard(v.Chain,v.Name,h,DateTime.UtcNow);c.Sells=v.Sales.Count(s=>s.PositionId==h.Position.Id);return c;}}return null;
  }
  internal CardData NetCard(string sale){
   foreach(var d in desks){var v=d.Trader.View();var s=v.Sales.FirstOrDefault(x=>x.Id==sale&&x.Last);if(s!=null)return NetCard(v.Chain,v.Name,s,d.Trader.Deals().FirstOrDefault(x=>x.Id==s.PositionId),v.Sales,DateTime.UtcNow);}return null;
  }
  // The totals of the page of the networks: of the network on the screen, or of all of them.
  internal CardEditor NetEditor(){var b=Board(null,NetScope.Shown==NetScope.Everything?CardBoard.Everything:CardBoard.Network+NetScope.Shown);return new CardEditor(b,LoadCard(),KeepCard);}
  // The rows of the pages of the networks. A row of BNB Chain opens the same card as its own page.
  void ShareHeld(object tag){string id=tag as string;if(id==null)return;if(id[0]=='n'){ShareNet(HeldCard(id));return;}foreach(var n in ActiveBookNames())foreach(var p in books[n].Positions)if("bsc|"+n+p.Address==id){ShareFrom(n,x=>x.Live==p);return;}ShareNet(null);}
  void ShareDeal(object tag){string id=tag as string;if(id==null)return;if(id[0]=='v'){ShareNet(NetCard(id.Substring(1)));return;}foreach(var n in ActiveBookNames())foreach(var t in books[n].History)if("b"+n+t.Time.Ticks+t.Address+t.Side==id){ShareFrom(n,x=>x.Trades.Contains(t));return;}}
  void ShareFrom(string wallet,Func<LedgerPosition,bool> which){CardData d=null;ViewBook(wallet,()=>{var p=Positions().FirstOrDefault(which);if(p!=null)d=Card(p);});ShareNet(d);}
  void ShareNetwork(){using(var f=NetEditor())ShowCard(f);}
  void ShareNet(CardData d){if(d==null){Notify("Esta posição não está mais na carteira da rede.","info",Theme.Cyan,false);return;}using(var f=new CardEditor(d,LoadCard(),null,KeepCard))ShowCard(f);}
 }
}

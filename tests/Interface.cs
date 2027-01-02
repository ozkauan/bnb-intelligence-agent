// Testes da interface: layout, desempenho e capturas. Compilados so na verificacao, nunca vao para o programa publicado.
// Todos os tokens, precos e operacoes daqui sao ficticios. As capturas saem com essa indicacao na propria imagem.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  static string Hash(int seed){var r=new Random(seed);var b=new byte[20];r.NextBytes(b);return "0x"+BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
  static Token Demo(int i,DateTime now){
   var r=new Random(1000+i);string[] first={"Lua","Pixel","Turbo","Nano","Mega","Capivara","Pinguim","Foguete","Panda","Robo","Gato","Tigre","Astro","Doge","Onda","Neon"},second={"Demo","Teste","Ficticio","Modelo"};string name=first[i%first.Length]+" "+second[i/first.Length%4];
   double mc=Math.Round(8000*Math.Pow(10,r.NextDouble()*2.6)),price=mc/1e9,liq=Math.Round(mc*(.08+r.NextDouble()*.25));
   var t=new Token{Address=Hash(i),Pair=Hash(i+50000),Dex=i%5==0?"uniswap":"pancakeswap",Symbol=(first[i%first.Length].Substring(0,Math.Min(5,first[i%first.Length].Length))+(i>=first.Length?i.ToString():"")).ToUpperInvariant(),Name=name,Source="DEX Screener (publico)",Price=price,MC=mc,Liquidity=liq,Volume=Math.Round(liq*r.NextDouble()*.9),Change=Math.Round((r.NextDouble()-.35)*40,1),Age=Math.Round(Math.Pow(10,r.NextDouble()*3.4)),Buys=r.Next(4,220),Sells=r.Next(3,140),Seen=now,Narrative=new[]{"Animais / cultura","IA / tecnologia","Ecossistema BNB","Nao classificado"}[i%4]};
   if(i%3!=2){t.SecuritySeen=now.AddSeconds(-r.Next(5,200));t.Honey=i%17==5?1:0;t.CannotSell=0;t.Mint=i%11==4?1:0;t.Blacklist=0;t.BuyTax=i%7==0?6:r.Next(0,3);t.SellTax=t.BuyTax;t.Top=r.Next(12,60);t.Dev=Math.Round(r.NextDouble()*12,1);t.Holders=r.Next(60,6200);t.LP=i%2==0?100:r.Next(0,90);t.OwnerRisks=t.OwnerMissing="";t.Creator=Hash(i+90000);t.SecurityFields="demo";t.Permission=new PermissionProof{Address=t.Address,Seen=now,HasCode=true,Issue="Leitura completa"};
    for(int h=0;h<5;h++)t.HolderRows.Add(Hash(i*10+h)+"  "+(9-h)+"%");}
   if(i%4==1){t.MigrationSeen=now;t.Migrated=i%8==1;t.MigrationEvidence="Four.meme: demonstracao";if(t.Migrated==false)t.CurveProgress=r.Next(35,98);}
   if(i%3==0){
    t.ChainSeen=now.AddSeconds(-20);t.TransferEvents=r.Next(20,90);t.RecentRecipients=r.Next(12,60);t.PeakBlockRecipients=r.Next(1,7);t.PeakBlockShare=r.Next(4,34);t.CreatorRecipients=r.Next(0,5);t.CreatorOverlap=i%12==0?31:r.Next(0,14);t.MultiRecipientTx=0;t.RepeatedRecipientShare=r.Next(0,20);t.ChainEvidence="Amostra de demonstracao: "+t.TransferEvents+" transferencias";t.LinksAt=now;t.Links=Enumerable.Range(0,40).Select(k=>new LinkRow{Wallet=Hash(i*7+k%14),Block="1",Tx="0x"+k,Origin=k%6==0?"Criador":"Pool"}).ToList();
    var bars=new List<Candle>();double p=price*.8;long start=((long)(now-new DateTime(1970,1,1)).TotalSeconds/60-40)*60;for(int k=0;k<40;k++){if(k==17||k==18)continue;double o=p,c=k==39?price:o*(1+(r.NextDouble()-.42)*.05);bars.Add(new Candle{Time=start+k*60,Open=o,Close=c,High=Math.Max(o,c)*(1+r.NextDouble()*.012),Low=Math.Min(o,c)*(1-r.NextDouble()*.012),Volume=300+r.NextDouble()*4000});p=c;}
    t.Bars=bars.ToArray();t.CandleCount=bars.Count;t.ChartSeen=now;t.ChartPair=t.Pair;t.ChartEvidence="GeckoTerminal OHLCV demonstracao";t.Structure=i%2==0?"Alta HH/HL":"Lateral / indefinida";t.VolumeRatio=.6+r.NextDouble();t.Uniformity=.5;t.Support=price*.86;t.Resistance=price*1.07;}
   if(i%6==0)t.VolumeGrowth=Math.Round(r.NextDouble()*80,1);return t;
  }
  // Books that pass the program's own reconciliation: cash, history and positions agree with each other.
  static void DemoBook(Book b,double cash,int trades,int seed,DateTime now,IList<Token> held){
   var r=new Random(seed);b.Cash=cash;double value=cash;var when=now.AddDays(-19);b.Equity.Add(new EquityPoint{Time=when,Value=cash});string[] setups={"Momentum","Migrated Four.meme","Narrativa","New Pool"},profiles={"Conservador","Moderado","Agressivo"};
   for(int i=0;i<trades;i++){
    when=when.AddMinutes(19*1440.0/(trades+1));double pnl=Math.Round((r.NextDouble()-.44)*2.6,2);string ca=Hash(700000+seed*1000+i),symbol="DEMO"+i,setup=setups[r.Next(4)],profile=profiles[r.Next(3)];double mc=Math.Pow(10,4+r.NextDouble()*2.2);double minutes=r.Next(6,119);
    b.History.Add(new Trade{Side="Compra virtual",Address=ca,Symbol=symbol,Amount=5,Time=when.ToLocalTime(),Strategy=setup,EntryProfile=profile,Engine=ObservationResearch.CurrentEngine,EntryMC=mc,Pair=Hash(i),QuoteSource="Demonstracao",Thesis="Demonstracao"});
    b.History.Add(new Trade{Side="Venda virtual",Address=ca,Symbol=symbol,Amount=5+pnl,Pnl=pnl,OutcomePnl=pnl,Time=when.AddMinutes(minutes).ToLocalTime(),MinutesHeld=minutes,Strategy=setup,EntryProfile=profile,Engine=ObservationResearch.CurrentEngine,EntryMC=mc,Pair=Hash(i),QuoteSource="Demonstracao",Thesis="Saida virtual: "+(pnl>0?"take profit parcial":"Stop loss")});value+=pnl;b.Equity.Add(new EquityPoint{Time=when.AddMinutes(minutes),Value=value});
   }
   // Older operations keep no cost record, as in the real files. In the newest ones the sheet closes with the amount of the trade.
   for(int i=b.History.Count/2/2*2;i<b.History.Count;i+=2){var buy=b.History[i];var sale=b.History[i+1];buy.Costs=CostSheet.Buy(5,.1,.25,1,1,30000);buy.PlannedPrice=.0001;buy.FillPrice=.0001*(1+(r.NextDouble()-.4)*.01);buy.DelayMs=5000+r.Next(9000);buy.QuoteAgeMs=300+r.Next(900);double lo=0,hi=50;for(int k=0;k<70;k++){double mid=(lo+hi)/2;if(CostSheet.Sell(mid,.1,.25,1,1,30000,false).Net<sale.Amount)lo=mid;else hi=mid;}
    sale.Costs=sale.ExitCosts=CostSheet.Sell(hi,.1,.25,1,1,30000,false);sale.EntryCosts=buy.Costs;sale.BestNet=Math.Max(sale.Pnl.Value,0)*20+3;sale.WorstNet=Math.Min(sale.Pnl.Value,0)*20-4;sale.BestGross=sale.BestNet+5;sale.SourceGapPct=(r.NextDouble()-.5)*6;}
   b.Cash=value;foreach(var t in held){b.Cash-=5;double entry=t.Price.Value*.91;b.Positions.Add(new Position{Address=t.Address,Symbol=t.Symbol,EntryPair=t.Pair,EntryDex=t.Dex,EntryPrice=entry,Qty=4.7/entry,Cost=5,InitialCost=5,Created=now.AddMinutes(-22),Strategy="Momentum",EntryProfile="Moderado",Engine=ObservationResearch.CurrentEngine,EntryLiquidity=t.Liquidity.Value,EntryMC=t.MC,LastSellTax=1,MaxMinutes=120,EntryCosts=CostSheet.Buy(5,.1,.25,1,1,t.Liquidity),BestNet=9.4,WorstNet=-5.2,BestGross=14.1,Thesis="Demonstracao"});b.History.Add(new Trade{Side="Compra virtual",Address=t.Address,Symbol=t.Symbol,Amount=5,Time=now.AddMinutes(-22).ToLocalTime(),Strategy="Momentum",EntryProfile="Moderado",Engine=ObservationResearch.CurrentEngine,EntryMC=t.MC,Pair=t.Pair,QuoteSource="Demonstracao",Thesis="Demonstracao"});}
   b.HighWater=b.Equity.Max(x=>x.Value);
  }
  void FillDemo(int count){
   var now=DateTime.UtcNow;for(int i=0;i<count;i++){var t=Demo(i,now);tokens[t.Address]=t;trackedQuotes[ObservationResearch.Key(t)]=t;}
   var held=tokens.Values.Where(t=>t.FreshChart&&t.EffectiveSellTax.HasValue&&!t.Blocked&&t.Mint!=1&&t.Liquidity>3000).Take(1).ToArray();
   DemoBook(books[PortfolioRules.Shared],300,34,1,now,held);DemoBook(books["Conservador"],100,16,2,now,new Token[0]);DemoBook(books["Moderado"],100,22,3,now,new Token[0]);DemoBook(books["Agressivo"],100,30,4,now,new Token[0]);
   // One candidate that satisfies every rule, so the real engine puts it under observation.
   var good=tokens.Values.First(t=>t.FreshChart&&!held.Contains(t)&&t.RecentSecurity);good.Honey=good.Mint=0;good.BuyTax=good.SellTax=1;good.Top=22;good.Dev=2;good.Liquidity=42000;good.Volume=18000;good.Change=14;good.Buys=130;good.Sells=60;good.Age=180;good.MC=310000;foreach(var c in good.Bars)c.Volume*=3;good.Structure="Alta HH/HL";good.VolumeRatio=1.4;good.CreatorOverlap=4;good.CreatorRecipients=2;good.ConfirmedPrice=new PriceProof{Address=good.Address,Pair=good.Pair,Dex=good.Dex,State="Preco corroborado (bruto)",Seen=now,PrimarySeen=now,Primary=good.Price,Secondary=good.Price*1.01,PrimaryLiq=good.Liquidity,SecondaryLiq=good.Liquidity};
   // The case of the audit: the sources cannot both be right, and the token stays blocked.
   var odd=tokens.Values.Where(t=>t.RecentSecurity&&!held.Contains(t)&&t!=good&&PoolIdentity.Executable(t)).Skip(2).First();odd.Symbol="CONTRA";odd.Honey=odd.Mint=odd.Blacklist=0;odd.BuyTax=odd.SellTax=0;odd.Dev=100;odd.Top=null;odd.Holders=1;odd.Buys=29;odd.Sells=11;odd.Change=9;odd.Liquidity=38000;odd.Volume=21000;odd.MC=260000;odd.Age=40;
   odd.GoPlus=new SourceAnswer("GoPlus",odd.SecuritySeen,new Dictionary<string,string>{{"creator_percent","1.000000"},{"holder_count","1"},{"buy_tax","0"},{"sell_tax","0"},{"is_honeypot","0"},{"is_mintable","0"},{"is_blacklisted","0"},{"cannot_sell_all","0"}});Contradicted=odd.Address;
   foreach(var x in new[]{new{H="api.gopluslabs.io",S="HTTP OK / conteudo insuficiente: sem analise do contrato",M=380L,B=false},new{H="api.honeypot.is",S="Timeout",M=8000L,B=true},new{H="bsc-rpc.publicnode.com",S="RPC parcial",M=140L,B=false},new{H="bsc-rpc.publicnode.com",S="RPC OK / campo opcional ausente",M=120L,B=false}})DiagnosticsLog.Api(x.H,"/demo","",x.S,x.M,300,x.B);
   var clock=new DateTime(now.Year,now.Month,now.Day,now.Hour,0,0,DateTimeKind.Utc);var d=stability.Data;d.Hours.Clear();for(int i=30;i>=0;i--){var hr=new Random(i);var hour=new StabilityHour{Hour=clock.AddHours(-i),UpSeconds=i==0?now.Minute*60:i==14?2900:3600,Interruptions=i==14?1:0,Restarts=i==14?1:0,LostSeconds=i==14?700:0,Cycles=118-hr.Next(4),Delayed=hr.Next(3),Beats=120,CpuBeats=120,CpuSum=120*(.7+hr.NextDouble()),CpuMax=4,RamSum=120*150e6,RamMax=(170+hr.Next(40))*1048576.0,Audits=300,AuditFailures=hr.Next(6),Evaluated=7000};hour.Builds.Add(BuildNumber);
    foreach(var c in new[]{new{K="curva",N=2900},new{K="pool",N=400},new{K="dados",N=1100},new{K="liquidez",N=700},new{K="momentum",N=900},new{K="goplus",N=350},new{K="concentracao",N=300},new{K="setup",N=320},new{K="elegivel",N=30}})hour.Classes[c.K]=c.N;hour.Reasons["Momentum nao confirmado"]=900;hour.Sources["DEX Screener"]=new[]{700,699,699,1};hour.Sources["Honeypot.is"]=new[]{120,101,101,19};for(int k=0;k<40+hr.Next(30);k++)hour.Contracts.Add("demo"+i+"-"+k);foreach(var c in hour.Classes)hour.Gates[c.Key]=c.Value;if(i<9)hour.ValidSeconds=hour.UpSeconds;d.Hours.Add(hour);}
   d.BestBuild=BuildNumber;d.Run=new ValidationRun{Build=BuildNumber,Start=now.AddHours(-8.6),End=now};d.Run.Totals=StabilityHour.Merge(d.Hours.Skip(d.Hours.Count-9));d.Stops.Clear();d.Stops.Add(new ValidationStop{When=now.AddHours(-9),Build=BuildNumber,Reason="scanner desligado",Hours=4.1});
   d.StreakStart=d.BestStart=now.AddHours(-13.2);d.LastBeat=d.BestEnd=now;
   foreach(var x in new[]{new{H="api.dexscreener.com",E="/latest/dex/tokens",S="HTTP OK / JSON",M=182L},new{H="api.gopluslabs.io",E="/token_security",S="HTTP OK / JSON",M=640L},new{H="api.honeypot.is",E="/IsHoneypot",S="HTTP OK / JSON",M=410L},new{H="api.geckoterminal.com",E="/ohlcv",S="HTTP 429",M=95L},new{H="bsc-rpc.publicnode.com",E="eth_call",S="RPC OK",M=77L}})DiagnosticsLog.Api(x.H,x.E,"",x.S,x.M,900,x.S=="HTTP 429");
   newsHeadlines=new List<string>{"Titulo de demonstracao sobre a BNB Chain","Titulo de demonstracao sobre agentes de IA"};newsState="Demonstração, sem consulta";lastSuccessfulCycle=cycleStarted=now;services.Scanner=services.Exits=services.Records=true;services.Collection=services.CycleEnd=services.MonitorPass=services.MonitorAnswer=now;foreach(var b in books)foreach(var p in b.Value.Positions)services.Assessed(CheckOf(b.Key,p),now,now);completedCycles=12;KeepSelection();
  }
  string Contradicted;void ShowContradiction(){Token t;if(tokens.TryGetValue(Contradicted,out t))Choose(t);}
  void DemoCycle(){autoPaper.Checked=true;RenderGrid();RunPaper();int k=0;foreach(var t in tokens.Values.Where(t=>t.RecentSecurity&&t.ConfirmedPrice==null&&!books.Any(b=>b.Value.Positions.Any(p=>p.Address==t.Address))).ToArray())if(k++%6==0)t.Honey=t.Honey==1?0:1;RunPaper();var shown=tokens.Values.FirstOrDefault(t=>t.ConfirmedPrice!=null);if(shown!=null)Choose(shown);RenderBook();RenderResearch();UpdateAgent();}
  static Bitmap Snap(Form f){
   // What is on the screen is the truth. A window larger than the screen is drawn by Windows into the image, which may miss a control that covers another.
   f.TopMost=true;f.Refresh();for(int i=0;i<4;i++){Application.DoEvents();System.Threading.Thread.Sleep(15);}f.Refresh();var size=f.ClientSize;var b=new Bitmap(size.Width,size.Height+Theme.S(28));
   using(var g=Graphics.FromImage(b)){
    bool seen=Screen.PrimaryScreen.Bounds.Contains(f.RectangleToScreen(f.ClientRectangle));if(!seen&&Environment.OSVersion.Platform==PlatformID.Win32NT){using(var whole=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(whole,new Rectangle(0,0,f.Width,f.Height));var o=f.PointToScreen(Point.Empty);g.DrawImage(whole,new Rectangle(0,0,size.Width,size.Height),new Rectangle(o.X-f.Left,o.Y-f.Top,size.Width,size.Height),GraphicsUnit.Pixel);}}else g.CopyFromScreen(f.PointToScreen(Point.Empty),Point.Empty,size);
    g.FillRectangle(Brushes.Black,0,size.Height,size.Width,Theme.S(28));TextRenderer.DrawText(g,"DEMONSTRAÇÃO  ·  tokens, preços e operações fictícios, usados só nos testes  ·  "+size.Width+"×"+size.Height+" a "+Math.Round(Theme.Scale*100)+"%",Theme.Ui(12),new Rectangle(10,size.Height,size.Width,Theme.S(28)),Color.Gold,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
   }return b;
  }
  // Windows normally keeps a window inside the screen, and the test machine has a small one.
  [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool MoveWindow(IntPtr window,int x,int y,int w,int h,bool paint);
  static MainForm Window(int w,int h,double scale,int count){
   Theme.Scale=(float)scale;var f=Open(NewFolder());f.FormBorderStyle=FormBorderStyle.None;f.StartPosition=FormStartPosition.Manual;f.MinimumSize=Size.Empty;f.WindowState=FormWindowState.Normal;f.Location=new Point(0,0);f.MaximumSize=new Size(6000,4000);f.ClientSize=new Size(w,h);if(Environment.OSVersion.Platform==PlatformID.Win32NT)MoveWindow(f.Handle,0,0,w,h,false);f.FillDemo(count);f.DemoCycle();return f;
  }
  public static void Captures(string folder,string only){
   Directory.CreateDirectory(folder);Action<string,int,int,double,Action<MainForm>> one=(name,w,h,scale,act)=>{if(only!=null&&!only.Split(',').Any(x=>name.StartsWith(x)))return;using(var f=Window(w,h,scale,90)){Cursor.Position=new Point(700,2);f.Show();Application.DoEvents();act(f);using(var b=Snap(f))b.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);Console.WriteLine("captura "+name);f.closing=true;}};
   Action<MainForm> pulse=f=>f.Go("Pulse");
   one("01-pulse",1920,1080,1,pulse);one("02-pulse-tabela",1920,1080,1,f=>f.TableMode(true));one("03-investigador",1920,1080,1,f=>f.Go("Investigador"));one("04-portfolio",1920,1080,1,f=>f.Go("Portfólio"));one("05-agente",1920,1080,1,f=>f.Go("Agente"));one("06-laboratorio",1920,1080,1,f=>f.Go("Laboratório"));
   one("07-descobrir",1920,1080,1,f=>f.Go("Descobrir"));one("08-narrativas",1920,1080,1,f=>f.Go("Narrativas"));one("09-diagnosticos",1920,1080,1,f=>f.Go("Diagnósticos"));one("10-configuracoes",1920,1080,1,f=>f.Go("Configurações"));one("11-replay",1920,1080,1,f=>f.Go("Replay"));
   one("12-limites",1920,1080,1,f=>f.Go("Agente",2));one("13-ordem-manual",1920,1080,1,f=>f.OpenTicket());one("14-comparar",1920,1080,1,f=>f.Go("Portfólio",2));one("15-funil",1366,768,1,f=>f.Go("Agente",1));one("16-historico",1366,768,1,f=>{f.Go("Portfólio",0);f.portfolioLists.Index=0;});one("17-rejeitadas",1366,768,1,f=>f.Go("Laboratório",4));
   one("18-pulse-1366",1366,768,1,pulse);one("19-pulse-1440",1440,900,1,pulse);one("20-pulse-1536",1536,864,1,pulse);one("21-pulse-2560",2560,1440,1,pulse);one("22-pulse-3840-200",3840,2160,2,pulse);one("23-pulse-1920-125",1920,1080,1.25,pulse);one("24-pulse-1920-150",1920,1080,1.5,pulse);
   one("25-agente-1366",1366,768,1,f=>f.Go("Agente"));one("26-portfolio-1366",1366,768,1,f=>f.Go("Portfólio"));one("27-laboratorio-1366",1366,768,1,f=>f.Go("Laboratório"));one("28-investigador-1366",1366,768,1,f=>f.Go("Investigador"));one("29-pulse-compacto",1920,1080,1,f=>{f.Prefs.Density="Compacto";f.PulseMode();f.RenderPulse(true);});one("30-pulse-expandido",1920,1080,1,f=>{f.Prefs.Density="Expandido";f.PulseMode();f.RenderPulse(true);});
   one("31-funil-1920",1920,1080,1,f=>f.Go("Agente",1));one("32-origem-dados",1920,1080,1,f=>{f.Go("Investigador");f.evidencePages.Index=4;f.ShowContradiction();});one("33-custos",1920,1080,1,f=>{f.Go("Portfólio",3);f.costPick=f.book.History.Last(h=>h.OutcomePnl.HasValue);f.RenderCosts();});one("34-resultados",1920,1080,1,f=>f.Go("Portfólio",4));one("35-estabilidade",1920,1080,1,f=>f.Go("Diagnósticos",4));
   one("52-risco-e-cadeia",1920,1080,1,P0Screen);one("52-risco-e-cadeia-1366",1366,768,1,P0Screen);one("53-seguranca-e-dados",1920,1080,1,f=>f.Go("Laboratório",11));
   one("36-contradicao",1920,1080,1,f=>{f.Go("Pulse");f.ShowContradiction();});one("37-custos-1366",1366,768,1,f=>f.Go("Portfólio",3));one("38-carteira-manual",1366,768,1,f=>{f.OpenTicket();f.UpdateAgent();});one("39-origem-1366",1366,768,1,f=>{f.Go("Investigador");f.evidencePages.Index=4;f.ShowContradiction();});one("40-diagnosticos-1366",1366,768,1,f=>f.Go("Diagnósticos"));
   foreach(var x in new[]{new[]{1920,1080,100},new[]{1366,768,100},new[]{2560,1440,150}})one("60-linha-do-tempo-"+x[0]+"-"+x[2],x[0],x[1],x[2]/100.0,f=>{f.HealthHeartbeat("Inicio");Fill526(f.journal,30,20,DateTime.UtcNow);f.journal.Store.Flush();f.Go("Diagnósticos",6);Until526(()=>f.historyGrid.RowCount>=200);f.HistoryFigures();});
   foreach(var x in SocialShots)one(x.Key,x.Value[0],x.Value[1],1,f=>{f.DemoSocial();f.Go("Narrativas",x.Value[2]);f.RenderSocial();});
   one("41-exibindo-outra",1920,1080,1,f=>{f.Go("Portfólio");f.portfolioView.SelectedItem="Agressivo";f.UpdateAgent();});one("42-exibindo-outra-1366",1366,768,1,f=>{f.portfolioView.SelectedItem="Agressivo";f.UpdateAgent();});one("43-quarentena",1920,1080,1,f=>{f.DemoCase();f.Go("Portfólio");f.UpdateAgent();});
   one("44-viabilidade",1920,1080,1,f=>{f.Go("Portfólio",3);f.costPick=f.selected.Address;f.RenderCosts();});one("45-fichas",1920,1080,1,f=>{f.DemoSheet();f.Go("Portfólio",5);});one("46-fichas-1366",1366,768,1,f=>{f.DemoSheet();f.Go("Portfólio",5);});one("47-criterios",1920,1080,1,f=>{f.DemoSheet();f.Go("Laboratório",6);});one("48-viabilidade-1366",1366,768,1,f=>{f.Go("Portfólio",3);f.costPick=f.selected.Address;f.RenderCosts();});
   one("17b-qualidade-rejeicoes",1920,1080,1,f=>{f.DemoRejections();f.Go("Laboratório",4);});one("17c-qualidade-rejeicoes-1366",1366,768,1,f=>{f.DemoRejections();f.Go("Laboratório",4);});
   one("17d-evolucao",1920,1080,1,f=>{f.DemoEvolution(12,8);f.DemoRejections();f.Go("Laboratório",8);});one("17e-evolucao-1366",1366,768,1,f=>{f.DemoEvolution(12,8);f.DemoRejections();f.Go("Laboratório",8);});one("17i-filtros-1366",1366,768,1,f=>{f.DemoRejections();f.Go("Laboratório",10);});one("17f-tamanho",1920,1080,1,f=>{f.DemoEvolution(12,8);f.Go("Laboratório",9);});one("17g-tamanho-1366",1366,768,1,f=>{f.DemoEvolution(12,8);f.Go("Laboratório",9);});one("17h-evolucao-150",2560,1440,1.5f,f=>{f.DemoEvolution(12,8);f.DemoRejections();f.Go("Laboratório",8);});
   one("70-dados-aprendizado-1366",1366,768,1,f=>{f.DemoLearning();f.Go("Laboratório",11);});Captures524(one);Captures524b(folder,only,one);Captures524d(folder,only);Captures524c(one);CapturesLab524(one);Captures530(folder,only);
   foreach(var x in new[]{new[]{1366,768,100},new[]{1920,1080,100},new[]{1920,1080,150}})one("72-prontidao-"+x[0]+"-"+x[2],x[0],x[1],x[2]/100.0,f=>{f.DemoReady();f.Go("Diagnósticos",7);});
   for(int i=0;i<6;i++)foreach(int w in new[]{1366,1920}){int n=i;one("71-experimentos-"+n+"-"+w,w,w==1366?768:1080,1,f=>{f.Go("Laboratório",12);f.roundSections.Index=n;f.RenderRound();});}
   foreach(var x in new[]{new[]{1366,768,100},new[]{1920,1080,100},new[]{1366,768,125}})one("80-redes-"+x[0]+"-"+x[2],x[0],x[1],x[2]/100.0,f=>{f.DemoDesk();f.Go("Redes");});
   // The other pages of the screen Redes, in the smallest and in the largest window.
   foreach(var x in new[]{new[]{1366,768},new[]{1920,1080}})one("83-controle-"+x[0],x[0],x[1],1,f=>{f.DemoTwin();f.Go("Redes");f.netSections.Index=f.netPages.FindIndex(p=>p.Title==TwinTitle);Application.DoEvents();f.TwinRender();});
   foreach(var x in new[]{new[]{1366,768},new[]{1920,1080}})one("84-tamanhos-"+x[0],x[0],x[1],1,f=>{f.DemoSizes();f.Go("Redes");f.netSections.Index=f.netPages.FindIndex(p=>p.Title==SizeTitle);Application.DoEvents();f.SizeRender();});
   foreach(var x in new[]{new[]{1366,768},new[]{1920,1080}}){for(int k=1;k<5;k++){int at=k;one("81-redes-aba"+at+"-"+x[0],x[0],x[1],1,f=>{f.DemoDesk();f.Go("Redes");f.netSections.Index=at;Application.DoEvents();f.RenderDesks();});}for(int k=0;k<4;k++){int at=k;one("82-analise-"+at+"-"+x[0],x[0],x[1],1,f=>f.DemoPost(at));}}
   // P2.1: real application captures, four scopes x nine pages x two layouts.
   foreach(var net in NetScope.Keys)foreach(var pg in NetScope.Pages)foreach(int w in new[]{1366,1920}){string n=net,q=pg;one("83-"+n+"-"+Array.IndexOf(NetScope.Pages,q)+"-"+w,w,w==1366?768:1080,w==1366?1.25:1,f=>f.DemoScope(n,q));}
   foreach(var net in NetScope.Keys)foreach(int tab in new[]{2,3}){string n=net;int at=tab;one("83-"+n+"-agente-"+(at==2?"limites":"perfis"),1366,768,1.25,f=>{f.DemoScope(n,"Agente");if(n==Chains.Bsc)f.Go("Agente",at);else{f.sheetOn.Tabs.Index=at;f.RenderNetwork();}});}
   CapturesCase(folder,only);
   // Every page of the redesign at the four sizes that its reference pictures use.
   one("zikao-11-parada-f12-1366-100",1366,768,1,f=>{f.Go("Agente");Press(f,Keys.F12);});one("zikao-12-pulse-tabela-1366-125",1366,768,1.25,f=>f.TableMode(true));
   // What the independent review asked to see: every failing source, late prices, the panel at the foot and the panel of the token over the lists.
   Action down=()=>DiagnosticsLog.Api("bsc-rpc.publicnode.com","eth_call","","Timeout",8000,0,true);Action<MainForm> over=f=>{f.Go("Pulse");f.Pick(f.pulseColumns[1].List.Rows[1]);};
   one("zikao-13-fontes-com-falha-1366-125",1366,768,1.25,f=>{down();f.Go("Pulse");f.UpdateAgent();});one("zikao-14-precos-atrasados-1366-100",1366,768,1,f=>{f.Go("Pulse");f.late.Set("DEX Screener sem resposta válida há 3min 34s. Os preços na tela são os da última leitura, às "+DateTime.Now.AddSeconds(-214).ToString("HH:mm:ss")+".","Ver fontes");});one("zikao-19-posicoes-sem-monitor-e-precos-atrasados-1366-100",1366,768,1,f=>{f.Go("Pulse");f.exitSwitch.Checked=false;f.UpdateAgent();f.late.Set("DEX Screener sem resposta válida há 3min 34s. Os preços na tela são os da última leitura, às "+DateTime.Now.AddSeconds(-214).ToString("HH:mm:ss")+".","Ver fontes");});
   foreach(var x in new[]{new[]{1366,768,100},new[]{1366,768,125},new[]{1920,1080,100}}){string tail="-"+x[0]+"-"+x[2];one("zikao-15-decisoes"+tail,x[0],x[1],x[2]/100.0,f=>{f.Go("Pulse");f.ToggleDock(0);});one("zikao-16-posicoes"+tail,x[0],x[1],x[2]/100.0,f=>{f.Go("Agente");f.ToggleDock(1);});if(x[0]==1366)one("zikao-17-painel-por-cima"+tail,x[0],x[1],x[2]/100.0,over);}
   one("zikao-18-patrimonio-sem-preco-1366-100",1366,768,1,f=>{var p=f.book.Positions[0];var t=f.tokens[p.Address].Copy();t.Seen=DateTime.UtcNow.AddHours(-1);f.tokens[p.Address]=t;f.trackedQuotes.Clear();f.Go("Portfólio",0);});
   int nth=0;foreach(var page in HeaderBar.Pages){string p=page,plain=new string(p.Normalize(System.Text.NormalizationForm.FormD).Where(ch=>ch<128).ToArray()).ToLowerInvariant();nth++;foreach(var x in new[]{new[]{1366,768,100},new[]{1366,768,125},new[]{1920,1080,100},new[]{1920,1080,125}})one("zikao-"+nth.ToString("00")+"-"+plain+"-"+x[0]+"-"+x[2],x[0],x[1],x[2]/100.0,f=>{if(p=="Investigador")f.Pick(f.ViewOf(f.selected));if(p=="Replay")f.DemoReplay();f.Go(p);});}
   Theme.Scale=1;
  }
  // Invented captures, so the page of the replay has something to compare.
  void DemoReplay(){
   var start=DateTime.UtcNow.AddHours(-20);frames.Clear();var random=new Random(4);double price=1;for(int i=0;i<1400;i++){price*=1+(random.NextDouble()-.497)*.05;var x=ReplayTests.Frame(start.AddSeconds(30*i),false,price,100000,i);x.Key=ReplayKey();frames.Add(x);}RunReplay();ShowReplay();
  }
  void DemoCase(){var p=book.Positions[0];var now=DateTime.UtcNow;var x=new EmptyPool{First=now.AddMinutes(-47),Last=PoolStub(p,now),Count=300};emptyPools[PoolKey(p)]=x;p.Suspicion=new LiquidityCase{Since=now.AddMinutes(-47),LastReading=now,Quarantined=now.AddMinutes(-17),Reason=ZeroPool,Reading="sem confirmacao (nenhum no respondeu)",OtherSeen=now.AddMinutes(-2),OtherIssue="ND"};}
  void DemoSheet(){
   var b=books[PortfolioRules.Shared];var r=new Random(8);var last=new Dictionary<string,Trade>();int n=0;foreach(var h in b.History){if(h.Side=="Compra virtual"){last[h.Address]=h;continue;}if(!h.OutcomePnl.HasValue||n++%4==3)continue;var s=Rebuild(PortfolioRules.Shared,h,last[h.Address]);h.PositionId=s.Id="demo"+n;s.Rebuilt=false;s.Build=BuildNumber;double liq=20000+r.Next(40000),top=r.Next(1,30);s.EntryPrice=.00012;s.ExitPrice=.00012*(1+s.NetPct/100+.09);s.EntryCosts=CostSheet.Buy(5,.06,.8,1,2,liq);s.ExitCosts=CostSheet.Sell(5,.06,.8,1,2,liq,false);s.BestGross=top;s.BestNet=top-10;s.WorstNet=Math.Min(s.NetPct.Value,-9);s.BestGrossMin=r.Next(1,9);s.BestNetMin=s.BestGrossMin;s.WorstNetMin=r.Next(9,20);s.Readings=200;s.EntryLiquidity=s.HighLiquidity=liq;s.ExitLiquidity=s.LowLiquidity=liq*(.5+r.NextDouble()/2);s.EntryVolume=18000;s.ExitVolume=6000;s.ExitBuys=12;s.ExitSells=25;
    var t=tokens.Values.First(x=>x.ConfirmedPrice!=null).Copy();t.Liquidity=liq;t.BuyTax=t.SellTax=r.Next(0,4);var v=Viable(t);var c=new RuleCase{Token=t,V=v,WatchPrice=t.Price*1.02};s.Facts=new EntryFacts{Rules=ShadowRule.Version,Structure=t.Structure,Score=71,Risk=28,MC=310000,Age=180,Liquidity=liq,Volume=18000,Buys=90,Sells=40,Change=14,VolumeRatio=1.4,Top=22,Dev=2,Holders=310,WatchPrice=.000123,Costs=v,Refused=c.Refused().ToList(),Unknown=c.Unknown().ToList()};for(int i=0;i<8;i++)s.Facts.Add(new PathPoint{M=i*2,P=top*Math.Sin(i/2.0),L=liq*(1-i*.03),V=18000-i*1500,B=90-i*9,S=40-i});
    foreach(int h2 in TradeSheet.Horizons)s.After[h2.ToString()]=h2==30?new AfterPoint{Quality="Sem cotação na janela"}:new AfterPoint{Quality="Cotação do mesmo pool",Change=r.Next(-30,40),Held=r.Next(-35,30),Liquidity=liq*.8};sheets.Add(s);}
  }

  // Every page at every size: nothing that can be clicked may end outside its container.
  static void Fits(Control c,string where){
   foreach(Control x in c.Controls){
    if(!x.Visible)continue;var scroll=c as ScrollableControl;bool canScroll=scroll!=null&&scroll.AutoScroll;
    if(!canScroll&&!(c is Grid)&&!(c is TextField)&&!(x is Toast)&&x.Width>0&&x.Height>0)Check(x.Left>=-1&&x.Right<=c.ClientSize.Width+1,"layout "+where+": "+x.GetType().Name+" \""+x.Text+"\" sai "+(x.Right-c.ClientSize.Width)+" px de "+c.GetType().Name);
    Fits(x,where);
   }
  }
  static void LayoutTest(){
   foreach(var s in new[]{new{W=1366,H=768,D=1.0},new{W=1366,H=768,D=1.25},new{W=1440,H=900,D=1.0},new{W=1536,H=864,D=1.0},new{W=1920,H=1080,D=1.0},new{W=2560,H=1440,D=1.0},new{W=3840,H=2160,D=1.0},new{W=1920,H=1080,D=1.25},new{W=1920,H=1080,D=1.5},new{W=3840,H=2160,D=1.5},new{W=3840,H=2160,D=2.0}})
    using(var f=Window(s.W,s.H,s.D,40)){f.Show();foreach(var page in HeaderBar.Pages){f.Go(page);var tabs=f.pages[page] as Sections??f.pages[page].Controls.OfType<Sections>().FirstOrDefault();for(int i=0;i<(tabs==null?1:tabs.Count);i++){if(tabs!=null)tabs.Index=i;Application.DoEvents();string where=s.W+"x"+s.H+" "+s.D*100+"% "+page+" "+i;Check(f.ClientSize.Width==s.W,"tamanho da janela "+where+", ficou "+f.ClientSize);Fits(f,where);}}Check(f.header.ShownPages>=(s.W/s.D>=1300?5:3)&&f.header.Shown.Concat(f.header.Rest).OrderBy(x=>x).SequenceEqual(HeaderBar.Pages.OrderBy(x=>x)),"navegacao em "+s.W+": "+f.header.ShownPages);f.closing=true;}
   Theme.Scale=1;
  }
  // The interface must never change what the engine decides or stores.
  static void EngineUntouchedTest(){
   using(var f=Window(1600,900,1,60)){
    f.Show();string key=f.ReplayKey(),state=State(f);var before=f.groups.ToDictionary(g=>g.Key,g=>string.Join("|",g.Value.Reasons.Values));var sel=f.selected.Address;
    foreach(var c in f.pulseColumns){foreach(var p in f.Prefs.Presets)c.UsePreset(p);c.Freeze(true);f.RenderTokens();c.Freeze(false);}f.TableMode(true);f.pulseSearch.Text="panda";f.TableMode(false);f.Prefs.Ignored.Add(f.tokens.Keys.First());f.RenderTokens();f.ToggleFavorite(f.shownViews[0]);f.minL.Value=99999;foreach(var page in HeaderBar.Pages)f.Go(page);
    foreach(var k in new[]{Keys.Control|Keys.D1,Keys.Control|Keys.D2,Keys.Control|Keys.D3,Keys.Control|Keys.D4,Keys.Escape,Keys.Enter,Keys.Space}){var m=new Message();f.ProcessCmdKey(ref m,k);}
    Check(f.ReplayKey()==key,"interface nao muda parametros");Check(State(f)==state,"interface nao compra nem vende");Check(f.autoPaper.Checked&&f.selected.Address==sel,"interface nao muda selecao nem estado");
    f.RunPaper();foreach(var g in f.groups)Check(before.ContainsKey(g.Key),"avaliacao continua com todos os tokens, inclusive ocultos");
    // Selection and scroll survive an update with other values.
    var list=f.pulseColumns[0].List;f.Go("Pulse");f.RenderTokens();int top=list.Rows.Count;if(top>6){f.Pick(list.Rows[3]);string a=f.SelectedAddress;foreach(var t in f.tokens.Values.ToArray()){var n=t.Copy();n.Seen=DateTime.UtcNow;n.MC=n.MC*1.1;f.Merge(n);}f.RenderGrid();Check(f.SelectedAddress==a&&list.Selected==a,"selecao preservada na atualizacao");}
    // Preferences go to their own file; a broken one never blocks the simulation.
    f.SavePrefsNow();string path=f.PrefsPath(),folder=f.folder;f.SavePrefs();f.SavePrefsNow();Check(File.Exists(path)&&!File.Exists(Path.Combine(folder,"interface-v1.json.tmp")),"preferencias gravadas");f.closing=true;File.WriteAllText(path,"{quebrado");
    using(var g=Open(folder)){Check(!g.storageFault&&g.Prefs.Columns.Count==3,"preferencias ilegiveis nao bloqueiam o agente");g.closing=true;}
   }
  }
  // Order is stable while frozen, new tokens wait and removed ones stay marked.
  static void FrozenTest(){
   Func<string,TokenView> v=k=>new TokenView{Key=k,Address=k,T=new Token{Address=k}};int waiting;var a=v("a");var b=v("b");var c=v("c");var shown=new List<TokenView>{a,b};
   var r=FrozenOrder.Apply(shown,new List<TokenView>{c,b},true,out waiting);Check(r.Count==2&&r[0]==a&&a.Gone&&r[1]==b&&waiting==1,"ordem congelada");Check(FrozenOrder.Apply(shown,new List<TokenView>{c,b},false,out waiting)[0]==c&&waiting==0,"ordem livre");
   double n;Check(FilterPanel.TryNumber("10k",out n)&&n==10000&&FilterPanel.TryNumber("1,5M",out n)&&n==1500000&&!FilterPanel.TryNumber("abc",out n),"numeros dos filtros");
   var f=new VisualFilter();f.Min["liquidez"]=1;Check(!f.Pass(v("x")),"filtro nao aprova valor desconhecido");Check(TokenImages.Trusted("https://cdn.dexscreener.com/x.png")&&!TokenImages.Trusted("http://cdn.dexscreener.com/x.png")&&!TokenImages.Trusted("https://exemplo.com/x.png"),"origem das imagens");
  }
  public static void Interface(){FrozenTest();EngineUntouchedTest();Zikao();LayoutTest();}

  // Time to refresh the list with new quotes and paint it, plus growth of resources after many cycles.
  public static void Performance(){
   Console.WriteLine("tokens | atualizar listas (ms) | pintar (ms) | ciclo de avaliacao (ms) | cards pintados");
   foreach(int n in new[]{10,50,100,250,500,1000})using(var f=Window(1920,1080,1,n)){
    f.Show();Application.DoEvents();var refresh=new List<double>();var paint=new List<double>();var cycle=new List<double>();var clock=new Stopwatch();
    for(int i=0;i<12;i++){foreach(var t in f.tokens.Values.ToArray()){var x=t.Copy();x.Seen=DateTime.UtcNow;x.MC=x.MC*(1+i*.001);f.tokens[x.Address]=x;}clock.Restart();f.RenderGrid();refresh.Add(clock.Elapsed.TotalMilliseconds);clock.Restart();foreach(var c in f.pulseColumns)c.List.Invalidate();f.inspector.Invalidate(true);f.Refresh();Application.DoEvents();paint.Add(clock.Elapsed.TotalMilliseconds);clock.Restart();f.RunPaper();cycle.Add(clock.Elapsed.TotalMilliseconds);}
    Func<List<double>,string> mid=l=>l.Skip(2).OrderBy(x=>x).ElementAt(5).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture);Console.WriteLine(n+" | "+mid(refresh)+" | "+mid(paint)+" | "+mid(cycle)+" | "+f.pulseColumns.Sum(c=>c.List.PaintedCards));f.closing=true;
   }
   using(var f=Window(1600,900,1,200)){f.Show();for(int i=0;i<20;i++){f.RenderGrid();f.Refresh();}GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();long before=GC.GetTotalMemory(true);int cached=Theme.CachedResources;for(int i=0;i<300;i++){f.Go(HeaderBar.Pages[i%HeaderBar.Pages.Length]);f.RenderGrid();f.Refresh();}GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();Console.WriteLine("300 trocas de tela: memoria gerenciada "+(GC.GetTotalMemory(true)-before)/1024+" KB, recursos graficos "+cached+" -> "+Theme.CachedResources);f.closing=true;}
  }
 }
}

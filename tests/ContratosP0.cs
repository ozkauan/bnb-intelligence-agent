using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BNBIntelligence {
 // A chain that never touches the network, for the tests of every front. Every address and value is fictitious.
 public sealed class FakeChain:ISpareChain {
  public string Off;public long Head=1000;public long Lag;public int Requests;public AskIssue Fail=AskIssue.None;public int FailTimes=int.MaxValue;public double LatencyMs=50;
  public DateTime Start=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);public double BlockSeconds=.45; // time of block 0
  public Func<ChainAsk,long,object> Answer=(ask,block)=>null; // the state of the chain at that block
  public readonly List<ChainLog> Events=new List<ChainLog>();public long LogSpan=5000; // the most blocks that one reading covers
  public readonly List<string> Studies=new List<string>();
  public DateTime At(long block){return Start.AddSeconds(block*BlockSeconds);}
  public string Refusal(string study){return Off;}
  bool Broken(ChainResult r,string study){Studies.Add(study);if(Off!=null){r.Issue=AskIssue.Off;r.Why=Off;return true;}Requests++;if(Fail!=AskIssue.None&&FailTimes-->0){r.Issue=Fail;r.Why="falha simulada";return true;}return false;}
  ChainStamp Stamp(long block){var at=At(Head);return new ChainStamp{BlockAt=At(block),AskedAt=at,ReceivedAt=at.AddMilliseconds(LatencyMs),AdjustedAt=at.AddMilliseconds(LatencyMs),LatencyMs=LatencyMs,Age=(at-At(block)).TotalSeconds};}
  public ChainAnswer Read(ChainRequest q){var r=new ChainAnswer{Node=q.Other?"no-b":"no-a"};if(Broken(r,q.Study))return r;long known=Head-Lag,block=q.Block??known;if(block>known){r.Issue=AskIssue.NotYet;r.Why="bloco ainda indisponivel";return r;}r.Block=block;r.Stamp=Stamp(block);r.Values=q.Asks.Select(a=>Answer(a,block)).ToArray();return r;}
  public ChainLogs Logs(LogRequest q){
   var r=new ChainLogs{Node="no-a"};if(Broken(r,q.Study))return r;if(q.From>q.To){r.Issue=AskIssue.BadRequest;r.Why="intervalo invalido";return r;}long known=Head-Lag;if(q.From>known){r.Issue=AskIssue.NotYet;r.Why="bloco ainda indisponivel";return r;}
   r.From=q.From;r.To=Math.Min(Math.Min(q.To,known),q.From+LogSpan-1);r.Complete=r.To==q.To;r.Block=r.To;r.Stamp=Stamp(r.To);
   r.Rows=Events.Where(e=>e.Block>=r.From&&e.Block<=r.To&&string.Equals(e.Address,q.Address,StringComparison.OrdinalIgnoreCase)&&Fits(e,q.Topics)).OrderBy(e=>e.Block).ThenBy(e=>e.Index).ToArray();return r;
  }
  // Like the nodes: null accepts anything, a list accepts any of its items.
  static bool Fits(ChainLog e,object[] topics){if(topics==null)return true;for(int i=0;i<topics.Length;i++){if(topics[i]==null)continue;var any=topics[i] as string[]??new[]{Convert.ToString(topics[i])};if(i>=e.Topics.Length||!any.Contains(e.Topics[i],StringComparer.OrdinalIgnoreCase))return false;}return true;}
 }
 public partial class MainForm {
  static partial void RiskTests(Dictionary<string,Action> to,FakeNet net);static partial void WalletTests(Dictionary<string,Action> to,FakeNet net);static partial void AccessTests(Dictionary<string,Action> to,FakeNet net);static partial void DataTests(Dictionary<string,Action> to,FakeNet net);
  static Dictionary<string,Action> TestsP0(FakeNet net){
   var all=new Dictionary<string,Action>{{"p0 contrato leituras",P0Readings},{"p0 contrato momentos",()=>P0Moments(net)},{"p0 contrato acesso",P0Access},{"p0 contrato opcoes e telas",P0Switches},{"p1 redes identidade",MultiIdentity}};
   RiskTests(all,net);WalletTests(all,net);AccessTests(all,net);DataTests(all,net);foreach(var x in JointP0(net))all[x.Key]=x.Value;return all;
  }
  static string P0Folder(){return NewFolder();}
  static bool Throws(Action a){try{a();return false;}catch(ArgumentException){return true;}}
  static void P0Readings(){
   ReadingBoard.Reset();var old=ReadingBoard.Now;var clock=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);ReadingBoard.Now=()=>clock;
   try{
    var a=new AssetKey(CA,PoolA,"pancakeswap");Check(a.Equals(new AssetKey(CA.ToUpperInvariant().Replace("0X","0x"),PoolA,"PancakeSwap"))&&!a.Equals(new AssetKey(CA,PoolA,"pancakeswap","base")),"a mesma chave, e outra rede nunca se mistura");Check(Throws(()=>new AssetKey("abc",PoolA,"x")),"contrato invalido");
    Func<double?,StudyReading> burned=v=>new StudyReading{Key="lp_queimada_pct",State=ReadingState.Proven,Value=v,Source="BNB Chain",Block=10,Coverage=1,Trust=Trust.High};
    foreach(var bad in new[]{burned(null),burned(double.NaN),burned(101),burned(-1),new StudyReading{Key="lp_queimada_pct",State=ReadingState.Proven,Value=1,Source="x"},new StudyReading{Key="lp_queimada_pct",State=ReadingState.Estimated,Value=1,Source="x"},new StudyReading{Key="lp_queimada_pct",State=ReadingState.Declared,Value=1},new StudyReading{Key="LP",State=ReadingState.Declared,Value=1,Source="x"},
     new StudyReading{Key="lp_queimada_pct",State=ReadingState.Unknown},new StudyReading{Key="lp_queimada_pct",State=ReadingState.Unknown,Why="sem resposta",Value=0},new StudyReading{Key="lp_queimada_pct",State=ReadingState.Declared,Value=1,Source="x",KnownAt=new DateTime(2026,1,1)},new StudyReading{Key="lp_queimada_pct",State=ReadingState.Declared,Value=1,Source="x",Coverage=2}})
     Check(Throws(()=>ReadingBoard.Put(a,bad)),"leitura malformada recusada");
    Check(ReadingBoard.Count==0,"nada malformado entrou");
    ReadingBoard.Put(a,StudyReading.Missing("lp_queimada_pct","sem resposta"));clock=clock.AddSeconds(30);ReadingBoard.Put(a,burned(40));clock=clock.AddSeconds(30);var future=burned(0);future.KnownAt=clock.AddHours(1);ReadingBoard.Put(a,future);
    var t0=new DateTime(2026,1,5,12,0,0,DateTimeKind.Utc);
    Check(ReadingBoard.At(a,t0.AddSeconds(-1)).Count==0,"antes de saber, nada");var first=ReadingBoard.At(a,t0.AddSeconds(29)).Single();Check(!first.Has&&!first.Value.HasValue&&first.Why=="sem resposta","ausencia continua ausencia");
    Check(ReadingBoard.At(a,t0.AddSeconds(59)).Single().Value==40&&ReadingBoard.At(a,t0.AddSeconds(60)).Single().Value==0,"cada momento ve so o que ja era conhecido, e ninguem data no futuro");Check(ReadingBoard.Before(a,t0.AddSeconds(60)).Single().Value==40&&ReadingBoard.Before(a,t0.AddSeconds(61)).Single().Value==0,"na mesma hora do relogio, a decisao fica com o que e certo que veio antes");Check(Throws(()=>ReadingBoard.At(a,new DateTime(2026,1,5))),"momento sem fuso recusado");
    var got=ReadingBoard.Get(a,"lp_queimada_pct");got.Value=99;Check(ReadingBoard.Get(a,"lp_queimada_pct").Value==0,"quem le nao muda o quadro");
    for(int i=0;i<ReadingBoard.Assets+50;i++)ReadingBoard.Put(new AssetKey("0x"+i.ToString("x").PadLeft(40,'0'),"",""),burned(1));Check(ReadingBoard.Count==ReadingBoard.Assets&&ReadingBoard.Get(a,"lp_queimada_pct")==null,"memoria com limite, sai o mais antigo");
    var rows=IndicatorRows(new[]{burned(40),StudyReading.Missing("bundle_pct","sem chave")});Check(rows.Count==2,"linhas da tela");Check(Title("lp_livre_pct")=="LP livre (%)"&&Title("vendas_reais_n")=="Vendas reais"&&Title("risco_rug")=="Risco rug"&&Title("cotacao_idade_s")=="Cotacao idade (s)","nomes para leitura");
   }finally{ReadingBoard.Now=old;ReadingBoard.Reset();}
  }
  static void P0Moments(FakeNet net){
   Moments.Reset();var heard=new List<Moment>();
   try{
    using(var f=Open(P0Folder())){
     Moments.Listen("teste",heard.Add);int broken=0;Moments.Listen("quebrado",m=>{broken++;throw new Exception("defeito do estudo");});
     f.book=f.books[W];var t=Safe(Quote(PoolA,1));f.tokens[CA]=t;f.TrackQuotes(new[]{t},"Monitor");Check(heard.Any(m=>m.Kind==MomentKind.Quote&&m.Flow=="Monitor"&&m.Token==t),"cotacao ouvida");
     double cash=f.book.Cash;Check(f.BuyCore(t,5,"teste",null,"Momentum")&&f.book.Positions.Count==1&&f.book.Cash==cash-5,"a compra nao depende do estudo que falha");
     var entry=heard.Single(m=>m.Kind==MomentKind.Entry);Check(entry.Address==CA&&entry.Wallet==W&&entry.Amount==5&&entry.Price==1&&entry.At.Kind==DateTimeKind.Utc,"entrada ouvida com carteira, valor e preco");
     f.SellCore(f.book.Positions[0],t,1,"teste",true);Check(f.book.Positions.Count==0&&heard.Any(m=>m.Kind==MomentKind.Exit&&m.Amount>0),"saida ouvida");
     Check(broken==Moments.MaxFaults&&Moments.Listeners.Single(x=>x.Study=="quebrado").Out,"o estudo que falha tres vezes para de escutar");
     f.CaptureDecision(t,W,"motivo de teste");var judged=heard.Last(m=>m.Kind==MomentKind.Refusal||m.Kind==MomentKind.Decision);Check(judged.Wallet==W&&judged.Reason=="motivo de teste"&&(judged.Kind==MomentKind.Refusal)==(f.Reject(t)!=null),"avaliacao ouvida, com a mesma regra do motor");
     Moments.Silence("teste");int n=heard.Count;f.TrackQuotes(new[]{Safe(Quote(PoolA,1.1))},"Monitor");Check(heard.Count==n,"quem saiu nao ouve mais");
    }
   }finally{Moments.Reset();}
  }
  static void P0Access(){
   var off=SpareChain.None;Check(off.Refusal("x")!=null&&off.Read(new ChainRequest{Study="x"}).Issue==AskIssue.Off&&!off.Logs(new LogRequest{Study="x"}).Ok&&Swaps.Read(new AssetKey(CA,PoolA,"d"),1,2,StudyPriority.Normal).Issue==AskIssue.Off,"sem acesso, a resposta e desligado, nunca zero eventos");
   var c=new FakeChain{Answer=(a,b)=>a.Method+b};c.Events.Add(new ChainLog{Address=PoolA,Block=10,Topics=new[]{"0x1","0x2"}});c.Events.Add(new ChainLog{Address=PoolA,Block=20,Topics=new[]{"0x1","0x3"}});
   var r=c.Read(new ChainRequest{Study="x",Asks=new[]{ChainAsk.Code(CA)},Block=5});Check(r.Ok&&(string)r.Values[0]=="eth_getCode5"&&r.Stamp.BlockAt==c.At(5),"cadeia falsa responde pelo bloco pedido");Check(c.Read(new ChainRequest{Study="x",Asks=new ChainAsk[0],Block=5000}).Issue==AskIssue.NotYet,"bloco futuro");
   Check(c.Logs(new LogRequest{Study="x",Address=PoolA,From=1,To=30,Topics=new object[]{"0x1",new[]{"0x3","0x4"}}}).Rows.Single().Block==20,"filtro de topicos");c.LogSpan=15;var part=c.Logs(new LogRequest{Study="x",Address=PoolA,From=1,To=30});Check(part.Rows.Length==1&&!part.Complete&&part.To==15,"leitura parcial diz ate onde foi");
   c.Fail=AskIssue.Transient;c.FailTimes=1;Check(!c.Logs(new LogRequest{Study="x",Address=PoolA,From=1,To=3}).Ok&&c.Logs(new LogRequest{Study="x",Address=PoolA,From=1,To=3}).Ok,"falha e volta");
   Check(AddressBook.KindOf("0x000000000000000000000000000000000000dEaD")==AddressKind.Burn&&AddressBook.KindOf(CA)==AddressKind.Unknown&&Throws(()=>AddressBook.Add(AddressKind.Locker,CA,"x",null)),"endereco conhecido exige fonte, e o resto e desconhecido");
  }
  static void P0Switches(){
   Studies.Use(null);foreach(var s in Studies.All)Check(!(s.Asks&&s.Default)&&Studies.On(s.Key)==s.Default&&s.Title.Length>5&&s.Note.Length>10,"o que consulta a rede vem desligado: "+s.Key);Check(Throws(()=>Studies.On("nada")),"opcao desconhecida");
   Check(Studies.All.Where(s=>s.Default).Select(s=>s.Key).SequenceEqual(new[]{Studies.Collection}),"so a coleta passiva vem ligada");Studies.Use(new Dictionary<string,bool>{{Studies.Access,true},{"antiga",true}});Check(Studies.On(Studies.Access)&&!Studies.On(Studies.Liquidity),"cada opcao e independente");Studies.Use(null);
   var js=new System.Web.Script.Serialization.JavaScriptSerializer();Check(js.Deserialize<UiPrefs>("{\"Version\":1}").Clean().Studies.Count==0&&js.Deserialize<UiPrefs>("{\"Studies\":null}").Clean().Studies!=null,"preferencias antigas abrem");
   using(var f=Open(P0Folder())){f.ChainStudiesTick(DateTime.UtcNow);f.ChainReports();string stage=NewFolder();f.ExportChainStudies(stage);f.CloseChainStudies();f.CloseChainStudies();Directory.Delete(stage,true);}
   var gone=Open(P0Folder());gone.Dispose();gone.CloseStudy("teste",()=>{throw new Exception("defeito ao fechar");});Check(gone.IsDisposed,"a falha de um estudo depois de fechar a janela nao derruba o programa");
  }
 }
}

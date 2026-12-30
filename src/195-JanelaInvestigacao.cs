using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BNBIntelligence {
 // The bar of the replay: buttons, and a line of time that can be dragged. It draws only what the replay lets it know.
 public sealed class ReplayBar:Surface {
  public CaseReplay Replay;public Action Changed;public bool Playing;public Action Play;bool drag;Rectangle line;
  public ReplayBar(){Dock=DockStyle.Bottom;Height=Theme.S(76);BackColor=Theme.BgAlt;AccessibleName="Replay da operação";}
  internal bool Has(string id){return Areas.Any(h=>h.Id==id&&h.Click!=null);}
  void Step(Action act){Ui.Try(()=>{act();Changed();});}
  int Button(Graphics g,int x,string text,string id,string tip,bool on,bool enabled,Action click){int w=Draw.Width(text,Theme.Ui(12,on))+Theme.S(20);var box=new Rectangle(x,Theme.S(8),w,Theme.S(26));Draw.Box(g,box,on?Theme.Mix(Theme.Blue,Theme.Panel,.3):enabled&&Hot(id)?Theme.Hover:Theme.Panel,on?Theme.Blue:Theme.Border,4);Draw.Text(g,text,Theme.Ui(12,on),box,enabled?Theme.Text:Theme.Text3,1);if(enabled)Hit(box,id,click,tip);return x+w+Theme.S(6);}
  protected override void Render(Graphics g){
   Draw.LineH(g,0,0,Width,Theme.Border);if(Replay==null)return;bool h=Replay.Hide;int x=Theme.S(12);
   x=Button(g,x,h?"Futuro oculto":"Ocultar o futuro","hide","Mostra só o que o programa já sabia naquele instante. O que chegou atrasado aparece na hora em que chegou.",h,true,()=>Step(()=>Replay.Hide=!Replay.Hide));x+=Theme.S(8);
   x=Button(g,x,"Início","start",null,false,h,()=>Step(()=>Replay.To(Replay.Start)));x=Button(g,x,"Fato anterior","back",null,false,h,()=>Step(Replay.Back));x=Button(g,x,"Próximo fato","next",null,false,h,()=>Step(Replay.Next));x=Button(g,x,"+10 s","s10",null,false,h,()=>Step(()=>Replay.Move(10)));x=Button(g,x,"+1 min","m1",null,false,h,()=>Step(()=>Replay.Move(60)));x=Button(g,x,Playing?"Pausar":"Reproduzir","play","Avança 5 segundos a cada quarto de segundo.",Playing,h,()=>{if(Play!=null)Play();});
   int pad=Theme.S(14);line=new Rectangle(pad,Theme.S(42),Math.Max(10,Width-2*pad),Theme.S(6));Draw.Box(g,line,Theme.Panel,Theme.Border,3);
   if(h){var a=Replay.Start;double all=Math.Max(1,(Replay.Limit-a).TotalSeconds),at=Math.Max(0,Math.Min(1,(Replay.Now-a).TotalSeconds/all));Draw.Box(g,new Rectangle(line.X,line.Y,Math.Max(3,(int)(line.Width*at)),line.Height),Theme.Mix(Theme.Blue,Theme.Panel,.7),null,3);Draw.Dot(g,line.X+(int)(line.Width*at)-Theme.S(6),line.Y-Theme.S(3),Theme.S(12),Theme.Text);Hit(new Rectangle(0,line.Y-Theme.S(6),Width,Theme.S(18)),"line",()=>{},(string)null);}
   Draw.Text(g,Replay.State(),Theme.Ui(12),new Rectangle(pad,Theme.S(54),Width-2*pad,Theme.S(18)),Theme.Text2);
  }
  void Drag(int x){double at=Math.Max(0,Math.Min(1,(double)(x-line.X)/line.Width));Step(()=>Replay.To(Replay.Start.AddSeconds((Replay.Limit-Replay.Start).TotalSeconds*at)));}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(Replay!=null&&Replay.Hide&&e.Button==MouseButtons.Left&&Math.Abs(e.Y-line.Y)<Theme.S(10)){drag=true;Drag(e.X);}}
  protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(drag)Drag(e.X);}
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);drag=false;}
 }

 public partial class MainForm {
  // One operation in a window of its own. It does not stop the program, and it only reads.
  internal sealed class CaseWindow:Dialog {
   readonly MainForm host;public readonly Sections Pages;readonly Grid sum,entry,checks,time,pos,exit,money,causes,lost,others;readonly LineChart chart=new LineChart{Title="Resultado durante a posição"};readonly Label head,note,otherNote;public readonly ReplayBar Bar=new ReplayBar();readonly ActionButton save,copy;readonly Timer clock=new Timer{Interval=250};readonly Picker kinds;readonly ComboBox kind;public CaseReplay Replay;bool filling;
   static readonly string[] Kinds={"Principais","Todos os fatos","Cotações usadas pelo motor","Estudos e risco","Falhas e lacunas"};
   Grid Lines(string first,bool narrow=false){var g=G(first,"Valor","Natureza","Registro");if(narrow)g.Widths(165,235,95,75);else g.Widths(205,545,90,165);g.Fixed=true;return g;}
   public CaseWindow(MainForm owner,string symbol):base("Investigação da operação, "+symbol,1180,660){
    host=owner;FormBorderStyle=FormBorderStyle.Sizable;MaximizeBox=MinimizeBox=true;MinimumSize=new Size(Theme.S(900),Theme.S(520));BackColor=Theme.Bg;Padding=Theme.Pad(12,6,12,0);
    sum=Lines("Resumo");entry=Lines("Informação na entrada");checks=G("Regra","Valor","Limite","Situação","Registro").Widths(150,330,240,110,150);checks.Fixed=true;checks.Empty="Nenhuma avaliação registrada até este momento.";
    time=G("Programa soube","Aconteceu","Atraso","Fato","Detalhe","Natureza","Registro").Widths(125,125,60,165,380,95,150);time.Fixed=true;time.Empty="Nenhum fato registrado até este momento.";kind=Choice(Kinds);kind.SelectedIndex=0;kind.SelectedIndexChanged+=delegate{Time();};kinds=new Picker(kind,230,"Mostrar");
    pos=Lines("Posição",true);exit=Lines("Saída",true);money=Lines("Movimento");causes=G("Grupo","Causa","Evidência").Widths(100,190,700);causes.Fixed=true;lost=G("O que não é possível saber","Por quê").Widths(300,600);lost.Fixed=true;lost.Empty="A lista aparece no fim da operação.";
    others=G("Uma coisa diferente","Resultado","Retorno","Saída","Duração","Natureza","Observação").Widths(210,80,75,150,70,85,420).Right(1,2,4);others.Fixed=true;others.Empty="Só depois do fim da operação e com o futuro à mostra.";otherNote=host.L("");otherNote.MaximumSize=new Size(Theme.S(1120),0);
    chart.Format=v=>Fmt.Change(v);chart.Base=0;chart.EmptyText="Sem leituras da posição até este momento.";note=host.L("A coluna Registro mostra o arquivo e a linha de onde veio cada valor.");
    Pages=new Sections(new[]{"Resumo","Entrada","Linha do tempo","Posição e saída","Caixa","Causas","E se"},Frame(sum),new Deck(true,8).Add(Frame(entry),1,120).Add(Frame(checks),1,120),Stack(Frame(time),host.Strip(kinds,note)),new Deck(true,8).Add(Frame(chart),1.1,120).Add(new Deck(false,8).Add(Frame(pos),1,300).Add(Frame(exit),1,300),1,120),Frame(money),new Deck(true,8).Add(Frame(causes),1.3,120).Add(Frame(lost),1,100),Stack(Frame(others),host.Strip(otherNote)));
    Pages.Changed=i=>Render();head=host.L("Lendo os registros desta operação...",13);save=host.B("Exportar diagnóstico (ZIP)",Save,Tone.Primary,"download");copy=host.B("Copiar resumo",()=>host.CopyText(CaseDocument.Text(Replay.View,false),"Diagnóstico copiado"),Tone.Quiet,"copy");save.Enabled=copy.Enabled=false;
    Controls.Add(Pages);Controls.Add(host.Strip(save,copy,head));Controls.Add(Bar);Bar.Changed=Render;Bar.Play=()=>{Run(!clock.Enabled);};clock.Tick+=delegate{if(Replay==null||!Replay.Hide){Run(false);return;}var was=Replay.Now;Replay.Move(5);if(Replay.Now==was)Run(false);else Render();};FormClosed+=delegate{clock.Stop();};Disposed+=delegate{clock.Dispose();};
   }
   internal int TimeRows{get{return time.RowCount;}} internal int OtherRows{get{return others.RowCount;}} // tests
   void Run(bool on){clock.Enabled=on;Bar.Playing=on;Bar.Invalidate();}
   public void Fault(string text){head.Text="Não foi possível ler esta operação: "+text;head.ForeColor=Theme.Amber;}
   public void Load(OperationCase c){Replay=new CaseReplay(c);Bar.Replay=Replay;save.Enabled=copy.Enabled=true;Render();}
   static Color Tone_(Basis n){return n==Basis.Fact?Theme.Text2:n==Basis.Hypothesis||n==Basis.Estimate?Theme.Amber:Theme.Text3;}
   static void Fill(Grid g,IEnumerable<CaseLine> all){int n=0;g.Sync(all.Select(x=>new GridRow(n++ +x.Item,x.Item,x.Value,Finding.Label(x.Nature),x.Ref??"").Tint(0,Theme.Text2).Tint(1,x.Nature==Basis.Missing?Theme.Text3:Theme.Text).Tint(2,Tone_(x.Nature)).Tint(3,Theme.Text3).Tip(1,x.Value.Length<70?null:x.Value).Tip(3,x.Ref)).ToArray());}
   // Only the page on the screen, and only from the view of the replay.
   public void Render(){
    if(Replay==null||filling)return;filling=true;try{var c=Replay.View;if(!Replay.Hide&&clock.Enabled)Run(false);Bar.Invalidate();
     var book=CaseAnalysis.Reconcile(c);head.Text=Names.Label(c.Wallet)+", "+(c.Opened==DateTime.MinValue?"antes da compra":CaseAnalysis.Hour(c.Opened)+(c.Done?" a "+CaseAnalysis.Hour(c.Closed):", aberta"))+". PnL e caixa: "+book.Verdict.ToLowerInvariant()+".";head.ForeColor=book.Verdict=="Divergente"?Theme.Red:Theme.Text2;
     switch(Pages.Index){
      case 0:Fill(sum,CaseDocument.Summary(c));break;case 1:Fill(entry,CaseAnalysis.Entry(c));int n=0;checks.Sync(c.Checks.Select(k=>new GridRow(n++ +k.Rule,k.Rule,k.Value,k.Limit,k.State,k.Ref).Tint(0,Theme.Text2).Tint(2,Theme.Text3).Tint(3,k.Pass==true?Theme.Green:k.Pass==false?Theme.Red:Theme.Text3).Tint(4,Theme.Text3).Tip(1,k.Value.Length<45?null:k.Value).Tip(4,k.Ref)).ToArray());break;
      case 2:Time();break;case 3:Chart(c);Fill(pos,CaseAnalysis.Position(c));Fill(exit,CaseAnalysis.Exit(c));break;case 4:Fill(money,book.Lines.Concat(new[]{new CaseLine{Item="Conclusão",Value=book.Verdict+". "+book.Why,Nature=book.Nature}}));break;
      case 5:causes.Sync(CaseAnalysis.Causes(c).OrderBy(f=>CaseAnalysis.Rank(f.Nature)).Select(f=>new GridRow(f.Key,CaseAnalysis.Group(f.Nature),f.Name,f.Text).Tint(0,f.Nature==Basis.Fact?Theme.Text:Tone_(f.Nature)).Tint(1,Theme.Text2).Tip(2,f.Text)).ToArray());lost.Sync(c.Missing.Select((m,i)=>new GridRow(i+m.What,m.What,m.Why).Tint(1,Theme.Text2).Tip(1,m.Why)).ToArray());break;
      case 6:string proof;var all=CaseAnalysis.WhatIf(c,out proof);otherNote.Text=CaseAnalysis.Warning+" "+proof;others.Sync(all.Select((w,i)=>new GridRow(i+w.Name,w.Name,Fmt.Signed(w.Usd),Fmt.Change(w.Percent),w.Exit??Fmt.None,Fmt.Age(w.Minutes),Finding.Label(w.Nature),w.Note).Tint(1,Sign(w.Usd)).Tint(2,Sign(w.Percent)).Tint(5,Tone_(w.Nature)).Tint(6,Theme.Text2).Tip(6,w.Note)).ToArray());break;}
    }finally{filling=false;}
   }
   void Chart(OperationCase c){
    Func<Func<CaseReading,double?>,KeyValuePair<DateTime,double>[]> of=f=>c.Readings.Where(r=>f(r).HasValue&&r.Known>=c.Opened&&c.Opened!=DateTime.MinValue).Select(r=>new KeyValuePair<DateTime,double>(r.Known,f(r).Value)).ToArray();var net=of(r=>r.Whole);var list=new List<LineSeries>{new LineSeries{Name="Líquido, se vendesse",Tint=Theme.BlueText,Points=net,Area=true},new LineSeries{Name="Preço",Tint=Theme.Text3,Points=of(r=>r.Gross)}};
    if(net.Length>1&&c.Config!=null&&c.Cash.Count(m=>!m.Buy&&!m.Final)==0)list.Add(new LineSeries{Name="Stop",Tint=Theme.Red,Points=new[]{new KeyValuePair<DateTime,double>(net[0].Key,-c.Config.Stop),new KeyValuePair<DateTime,double>(net[net.Length-1].Key,-c.Config.Stop)}});chart.Series=list;chart.Note=c.Readings.All(r=>r.Sparse)&&net.Length>0?"Só os pontos guardados na ficha":"";chart.Invalidate();
   }
   void Time(){
    if(Replay==null)return;var c=Replay.View;int k=kind.SelectedIndex;IEnumerable<CaseEvent> all=c.Events;
    if(k==0)all=all.Where(e=>e.Main||e.Kind=="contrato"||e.Kind=="liquidez"||e.Title.StartsWith("Cotação ",StringComparison.Ordinal));else if(k==3)all=all.Where(e=>e.Kind=="estudo"||e.Kind=="risco"||e.Kind=="contrato"||e.Kind=="liquidez");else if(k==4)all=all.Where(e=>e.Kind=="lacuna"||e.Kind=="fonte"||e.Kind=="programa");
    else if(k==2){string last=null;var l=new List<CaseEvent>();foreach(var q in c.Quotes.Where(q=>q.Engine)){string print=q.Price+"|"+q.Print;if(print==last)continue;last=print;l.Add(new CaseEvent{At=q.Known,Known=q.Known,Kind="cotacao",Title=q.Flow,Text=Fmt.Price(q.Price)+", liquidez "+Fmt.Usd(q.Liquidity)+", volume 5 min "+Fmt.Usd(q.Volume)+", "+Fmt.Count(q.Buys)+" compras e "+Fmt.Count(q.Sells)+" vendas"+(q.Refused?". Recusada":""),Ref=q.Ref});}all=l;}
    var rows=all.ToArray();time.Sync(rows.Skip(Math.Max(0,rows.Length-3000)).Select((e,i)=>new GridRow(i+"|"+e.Known.Ticks+e.Title,CaseAnalysis.Hour(e.Known),e.Late>=1?CaseAnalysis.Hour(e.At):"",e.Late>=1?CaseReader.Sec(e.Late):"",e.Title,e.Text,Finding.Label(e.Nature),e.Ref??"").Tint(1,Theme.Text3).Tint(2,e.Late>=60?Theme.Amber:Theme.Text3).Tint(3,e.Kind=="compra"||e.Kind=="venda"?Theme.BlueText:e.Kind=="lacuna"?Theme.Amber:Theme.Text).Tint(4,Theme.Text2).Tint(5,Tone_(e.Nature)).Tint(6,Theme.Text3).Tip(4,e.Text.Length<60?null:e.Text).Tip(6,e.Ref)).ToArray());
   }
   void Save(){using(var d=new SaveFileDialog{Filter="ZIP|*.zip",FileName="bnb-operacao-"+Safe_(Replay.Full.Symbol)+"-"+Replay.Full.Opened.ToLocalTime().ToString("yyyyMMdd-HHmm")+(Replay.Hide?"-parcial":"")+".zip"})if(d.ShowDialog(this)==DialogResult.OK){WriteCase(Replay.View,d.FileName);host.Notify("Arquivo salvo: "+Path.GetFileName(d.FileName),"download",Theme.Green,false);}}
   static string Safe_(string s){string t=new string((s??"").Where(ch=>ch<128&&char.IsLetterOrDigit(ch)).Take(20).ToArray());return t.Length==0?"token":t;}
  }
  // The same cleaning and the same check of every other export of the program.
  internal static IntegrityReport WriteCase(OperationCase c,string path){
   string root=Path.Combine(Path.GetTempPath(),"bnb-operacao-"+Guid.NewGuid().ToString("N")),tmp=path+".tmp-"+Guid.NewGuid().ToString("N")+".zip";try{Directory.CreateDirectory(root);foreach(var f in CaseDocument.Files(c))File.WriteAllText(Path.Combine(root,f.Key),f.Value,new System.Text.UTF8Encoding(!f.Key.EndsWith(".json",StringComparison.Ordinal)));var check=ExportCleaner.Finish(root,DiagnosticsLog.Session,tmp);Deliver(tmp,path);return check;}
   finally{try{if(File.Exists(tmp))File.Delete(tmp);if(Directory.Exists(root))Directory.Delete(root,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
  }

  // ---- The ways in: history, closed positions, records and open positions
  internal CaseWindow caseWindow; // the last one opened
  void OpenCase(string wallet,LedgerPosition p){
   if(p==null){Notify("Escolha uma operação.","info",Theme.Amber,false);return;}var w=new CaseWindow(this,p.Symbol){Icon=Icon,StartPosition=FormStartPosition.CenterScreen};caseWindow=w;w.FormClosed+=delegate{if(caseWindow==w)caseWindow=null;w.Dispose();};
   var room=Screen.FromControl(this).WorkingArea.Size;w.Size=new Size(Math.Min(w.Width,room.Width),Math.Min(w.Height,room.Height));w.Show(this);FillCase(w,CaseOf(wallet,p));
  }
  async void FillCase(CaseWindow w,CaseInput x){try{DiagnosticsLog.Flush();var c=await Task.Run(()=>ReadCase(x));if(!w.IsDisposed)w.Load(c);}catch(Exception e){Crash("Investigação da operação",e);if(!w.IsDisposed)w.Fault(e.Message);}}
  void OpenCase(Trade t){if(t!=null)OpenCase(BookName(),CasePosition(BookName(),t));}
  void OpenCase(Position p){if(p!=null)OpenCase(BookName(),Ledger.Build(book).FirstOrDefault(x=>x.Live==p));}
  void OpenCaseSheet(){var s=sheetRows.FirstOrDefault(x=>x.Id==sheetPick);if(s==null){OpenCase(BookName(),null);return;}OpenCase(s.Wallet,Ledger.Build(books[s.Wallet]).FirstOrDefault(p=>p.Trades.Any(t=>t.PositionId!=null&&t.PositionId==s.Id)||string.Equals(p.Address,s.Address,StringComparison.OrdinalIgnoreCase)&&Math.Abs((p.Closed-s.Closed.ToUniversalTime()).TotalSeconds)<5));}

  // ---- Laboratory, Experiments
  Grid caseGrid;Label caseNote;
  partial void CasePage(List<StudyPage> to){
   caseGrid=G("Encerrada","Token","Carteira","Resultado","PnL e caixa","Regra da saída","Reação","Maior intervalo sem preço","Além do stop","Causa comprovada").Widths(90,85,110,75,90,150,70,120,80,170).Right(3,6,7,8);caseGrid.Empty="Nenhuma operação guardada. Ligue \"Diagnóstico de cada operação\" em Configurações.";
   caseGrid.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex>=0)OpenKept(caseGrid.Rows[e.RowIndex].Tag as string);};caseNote=L("");caseNote.MaximumSize=new Size(Theme.S(1100),0);to.Add(new StudyPage{Title="Operações",Content=Stack(Frame(caseGrid),Strip(caseNote)),Render=RenderCases});
  }
  void OpenKept(string id){var r=caseStore==null?null:caseStore.Rows.FirstOrDefault(x=>x.Id==id);if(r==null||!books.ContainsKey(r.Wallet))return;OpenCase(r.Wallet,Ledger.Build(books[r.Wallet]).FirstOrDefault(p=>CaseReader.IdOf(r.Wallet,p)==id));}
  void RenderCases(){
   var a=caseStore==null?new CaseRow[0]:caseStore.Rows;caseNote.Text=CaseSummary(a,Studies.On(StudiesP1.Cases),CaseTrouble());
   caseGrid.Sync(a.Take(1000).Select(r=>new GridRow(r.Id,r.Closed.ToLocalTime().ToString("dd/MM HH:mm"),r.Symbol,Names.Label(r.Wallet),Fmt.Signed(r.Net),r.Verdict,Names.Human(r.Rule),CaseReader.Sec(r.Reaction),CaseReader.Sec(r.LongestGap),r.Beyond.HasValue?r.Beyond.Value.ToString("0.0")+" p.p.":Fmt.None,r.Cause??"nenhuma").Key(0,r.Closed.Ticks).Key(6,r.Reaction??-1).Key(7,r.LongestGap??-1).Key(8,r.Beyond??-1).Tint(3,Sign(r.Net)).Tint(4,r.Verdict=="Divergente"?Theme.Red:Theme.Text2)).ToArray());
  }
 }
}

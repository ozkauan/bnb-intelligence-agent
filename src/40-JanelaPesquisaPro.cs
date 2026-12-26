using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Automation;

namespace BNBIntelligence {
 public partial class MainForm{
  TabPage studio;Panel chartCanvas;RichTextBox inspector,studyReport,chainReport,socialReport;bool showMap;Token chartToken;TextBox walletInput;
  void BuildStudio(){
   studio=Page("PESQUISA PRO");var section=new TabControl{Dock=DockStyle.Fill};
   Func<string,TabPage> tab=name=>{var page=new TabPage(name){BackColor=Bg,ForeColor=TextColor,Padding=new Padding(6)};section.TabPages.Add(page);return page;};
   var screen=tab("Gráfico e clusters");var analysis=tab("Validação");var wallets=tab("Carteiras");var social=tab("Tendências");var networks=tab("Redes");
   studio.Controls.Add(section);
   var split=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1};
   split.RowStyles.Add(new RowStyle(SizeType.Percent,55));split.RowStyles.Add(new RowStyle(SizeType.Percent,45));split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   chartCanvas=new Panel{Dock=DockStyle.Fill,BackColor=PanelColor};chartCanvas.Paint+=DrawSignals;chartCanvas.Resize+=delegate{chartCanvas.Invalidate();};
   inspector=R();split.Controls.Add(chartCanvas,0,0);split.Controls.Add(inspector,0,1);screen.Controls.Add(split);
   screen.Controls.Add(Flow(B("Candles 1 min",delegate{showMap=false;RefreshStudio();}),B("Mapa de transferências",delegate{showMap=true;RefreshStudio();}),B("Atualizar evidências",async delegate{var t=FocusedToken()??selected;if(t==null||busy)return;selected=t;await Audit();RefreshStudio();}),L("Selecione um token no Agente automático.",9)));
   studyReport=R();analysis.Controls.Add(studyReport);analysis.Controls.Add(Flow(B("Atualizar resultados",RefreshStudio),B("Exportar diagnóstico",delegate{tabs.SelectedTab=diagnosticsPage;}),L("Observação sem ordens. Janela de 30 a 32 min.",9)));
   chainReport=R();walletInput=T("",420);wallets.Controls.Add(chainReport);wallets.Controls.Add(Flow(L("Endereço BSC público"),walletInput,B("Seguir / retirar",delegate{
    string w=walletInput.Text.Trim().ToLowerInvariant();if(!PublicApi.IsAddress(w)||studiesFault)return;
    var copy=new HashSet<string>(watchList,StringComparer.OrdinalIgnoreCase);if(!copy.Remove(w))copy.Add(w);Atomic(Path.Combine(folder,"watch7.txt"),string.Join(Environment.NewLine,copy));watchList=copy;RefreshStudio();
   })));
   var paste=T("",390);paste.Multiline=true;paste.Height=105;paste.Dock=DockStyle.Top;paste.MaxLength=40000;paste.ScrollBars=ScrollBars.Vertical;
   socialReport=R();var query=T("BNB OR Binance OR 币安",235);social.Controls.Add(socialReport);social.Controls.Add(paste);
   social.Controls.Add(Flow(B("Analisar textos locais",delegate{socialReport.Text=ResearchTests.TextStats(paste.Lines);}),B("RSS e radar",delegate{ShowThemes();}),query,B("Consultar X",async delegate{
    string q=query.Text.Trim();if(q.Length==0||q.Length>400)return;
    if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BNB_X_BEARER"))){socialReport.Text=PublicApi.Social(q);return;}
    if(MessageBox.Show(this,"Enviar a consulta à API do X? Seu plano pode cobrar por esta busca.","X • acesso opcional",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    try{var text=await Task.Run(()=>PublicApi.Social(q));if(!closing)socialReport.Text=text;}catch{if(!closing)socialReport.Text="X indisponível. Confira permissão, saldo e limite de acesso.";}
   })));
   socialReport.Text="Cole textos públicos, um por linha. A análise local conta termos e repetições. X é opcional e usa a variável BNB_X_BEARER. Não cole segredos aqui.";
   var lookup=T("meme",230);var market=G("Rede","Token","USD","Liquidez","Vol. 5m","5m","DEX","Contrato","Par");networks.Controls.Add(market);Sandbox(networks,market);var msg=L("BSC • Ethereum • Base • Solana • sem auditoria nesta aba.",9);
   networks.Controls.Add(Flow(lookup,B("Buscar em 4 redes",async delegate{
    string term=lookup.Text.Trim();if(term.Length<2||term.Length>100)return;
    msg.Text="Consultando DEX Screener…";market.Rows.Clear();
    try{var rows=await Task.Run(()=>PublicApi.Explore(term));if(closing)return;market.Rows.Clear();
     foreach(var q in rows){int index=market.Rows.Add(q.Chain,q.Symbol,Dec(q.Price),USD(q.Liquidity),USD(q.Volume),P(q.Change),q.Dex,q.Address,q.Pair);market.Rows[index].Tag=q;}
     msg.Text=rows.Count+" pares • BSC, Base, Ethereum e Solana • "+DateTime.Now.ToString("HH:mm:ss")+" • leitura";
    }catch{if(!closing)msg.Text="Consulta indisponível. Dados ND.";}
   }),msg));
  }
  void ShowThemes(){
   var b=new StringBuilder("RADAR   /   termos locais e títulos RSS disponíveis\n");var list=tokens.Values.Where(t=>Fresh(t)).ToArray();
   foreach(var group in list.GroupBy(t=>t.Narrative).OrderByDescending(g=>g.Sum(t=>t.Volume??0)))b.AppendLine(group.Key+"   "+group.Count()+" tokens   volume 5 min "+USD(group.Sum(x=>x.Volume??0)));
   b.AppendLine("\nSímbolos repetidos • pode haver cópias ou coincidências");
   foreach(var group in list.Where(x=>!string.IsNullOrWhiteSpace(x.Symbol)).GroupBy(x=>x.Symbol.Trim().ToUpperInvariant()).Where(g=>g.Count()>1))b.AppendLine(group.Key+" × "+group.Count());
   b.AppendLine("\nRSS • "+ResearchTests.TextStats(newsHeadlines));foreach(var title in newsHeadlines)b.AppendLine(title);
   socialReport.Text=b.ToString();
  }
  void RefreshStudio(){
   if(chartCanvas==null||closing)return;
   chartToken=FocusedToken()??selected;var t=chartToken;chartCanvas.Invalidate();
   studyReport.Text=StudyText();chainReport.Text="Lista local • "+watchList.Count+"\n"+string.Join("\n",watchList.Take(60))+"\n"+WalletReport();
   if(t==null){inspector.Text="Escolha um token no painel do agente.";return;}
   var s=ResearchTests.Analyze(t,null,Wallets(t).Any(w=>watchList.Contains(w)));
   var b=new StringBuilder(t.Symbol+"    "+t.Address+"\n");
   b.AppendLine("VWAP "+Dec(s.Vwap)+"   suporte "+Dec(s.Low)+"   resistência "+Dec(s.High)+"   5 min "+P(s.Trend5)+"   volume relativo "+Dec(s.VolRatio));
   b.AppendLine("Sinais experimentais • "+string.Join(", ",s.Names)+"   "+string.Join(" • ",s.Alerts));
   b.AppendLine("RSS • "+NewsMatches(t));b.AppendLine(t.ChainEvidence??"Sem dados de transferências");
   if(t.Links!=null&&t.RecentChain){
    foreach(var g in t.Links.GroupBy(x=>x.Wallet).OrderByDescending(g=>g.Count()).Take(24))b.AppendLine(g.Key+"   "+g.Count()+" transferências • "+string.Join(" + ",g.Select(x=>x.Origin).Distinct()));
   }
   b.AppendLine(StressText());inspector.Text=b.ToString();
  }
  void DrawSignals(object sender,PaintEventArgs e){
   var g=e.Graphics;int w=chartCanvas.ClientSize.Width,h=chartCanvas.ClientSize.Height;if(w<200||h<100)return;
   var t=chartToken;if(t==null)return;
   Action<string,int,int,Color> label=(txt,x,y,c)=>TextRenderer.DrawText(g,txt,Font,new Point(x,y),c,TextFormatFlags.NoPrefix);
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   if(showMap){
    label(t.Symbol+"  /  Pool em verde • criador em amarelo • raio por frequência • amostra, não saldo",10,6,Muted);
    if(t.Links==null||!t.RecentChain||t.Links.Count==0){label("Sem transferências recentes verificadas",20,45,Gold);return;}
    var groups=t.Links.GroupBy(x=>x.Wallet).OrderByDescending(x=>x.Count()).Take(20).ToArray();
    for(int i=0;i<groups.Length;i++){
     var row=groups[i];double angle=i*2*Math.PI/groups.Length;
     int x=(int)(w/2+w*.39*Math.Cos(angle)),y=(int)(h/2+12+(h-88)*.46*Math.Sin(angle)),r=Math.Min(15,4+row.Count());
     foreach(var origin in row.Select(v=>v.Origin).Distinct()){bool pool=origin=="Pool";using(var pen=new Pen(Color.FromArgb(140,pool?Green:Gold),1.4f))g.DrawLine(pen,w/2+(pool?-62:62),h/2+12,x,y);}
     using(var fill=new SolidBrush(row.Select(v=>v.Origin).Distinct().Count()>1?Red:Blue))g.FillEllipse(fill,x-r,y-r,r*2,r*2);
     label(row.Key.Substring(2,5),x+9,y-10,TextColor);
    }
    label("POOL",w/2-86,h/2,Green);label("CRIADOR",w/2+28,h/2,Gold);return;
   }
   if(!t.FreshChart||t.Bars==null||t.Bars.Length<2){label("Velas indisponíveis. Atualize as evidências do token selecionado.",14,20,Muted);return;}
   var bars=t.Bars;double hi=bars.Max(x=>x.High),lo=bars.Min(x=>x.Low),max=bars.Max(x=>x.Volume);
   if(hi<=lo)return;Func<double,int> Y=p=>34+(int)((hi-p)/(hi-lo)*(h-73));float step=(w-125f)/bars.Length;
   for(int j=0;j<=4;j++){double v=lo+(hi-lo)*j/4;using(var pen=new Pen(BorderColor))g.DrawLine(pen,8,Y(v),w-110,Y(v));label(Dec(v),w-106,Y(v)-10,Muted);}
   double sum=0,total=0;PointF? last=null;
   for(int i=0;i<bars.Length;i++){var c=bars[i];float x=12+step*(i+.5f);var color=c.Close>=c.Open?Green:Red;
    using(var pen=new Pen(color))g.DrawLine(pen,x,Y(c.High),x,Y(c.Low));
    using(var brush=new SolidBrush(color)){g.FillRectangle(brush,x-step*.29f,Math.Min(Y(c.Open),Y(c.Close)),step*.58f,Math.Max(1,Math.Abs(Y(c.Close)-Y(c.Open))));if(max>0){float height=(float)(c.Volume/max*25);g.FillRectangle(brush,x-step*.29f,h-height-4,step*.58f,height);}}
    sum+=(c.High+c.Low+c.Close)/3*c.Volume;total+=c.Volume;if(total>0){var pt=new PointF(x,Y(sum/total));if(last.HasValue)using(var pen=new Pen(Gold,1.6f))g.DrawLine(pen,last.Value,pt);last=pt;}
   }
   label(t.Symbol+"   /   1 min    •    "+bars.Length+" velas fechadas    •    VWAP da janela em amarelo    •    volume abaixo",12,6,Gold);
  }
 }
}

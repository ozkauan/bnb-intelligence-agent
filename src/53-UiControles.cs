using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public enum Tone {Quiet,Primary,Gold,Danger}

 // Keyboard friendly button drawn with the design tokens.
 public sealed class ActionButton:Button {
  bool over,down;public Tone Tone;public string Icon;public bool On;public Color? OnColor;
  public ActionButton(string text,Action click,Tone tone=Tone.Quiet,string icon=null){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque,true);
   Text=text;Tone=tone;Icon=icon;Font=Theme.Ui(13,true);Height=Theme.S(30);Margin=Theme.Pad(0,0,8,0);Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;AccessibleName=text;Fit();
   Click+=delegate{Ui.Try(click);};
  }
  public ActionButton Fit(){Width=Draw.Width(Text,Font)+Theme.S(Text.Length==0?14:22)+(Icon==null?0:Theme.S(Text.Length==0?16:20));return this;}
  public void Set(string text,Tone tone,string icon,bool enabled=true){if(Text==text&&Tone==tone&&Icon==icon&&Enabled==enabled)return;Text=text;Tone=tone;Icon=icon;Enabled=enabled;AccessibleName=text;Invalidate();}
  protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){over=down=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(Parent==null?Theme.Panel:Parent.BackColor);Color back=Theme.Card,border=Theme.Border,ink=Theme.Text;
   if(Tone==Tone.Primary){back=Theme.Blue;border=back;ink=Color.White;}else if(Tone==Tone.Gold){back=Theme.Gold;border=back;ink=Theme.Bg;}else if(Tone==Tone.Danger){back=Theme.Mix(Theme.Red,Theme.Panel,.14);border=Theme.Mix(Theme.Red,Theme.Panel,.5);ink=Theme.Red;}
   if(On){var c=OnColor??Theme.Gold;back=Theme.Mix(c,Theme.Panel,.14);border=Theme.Mix(c,Theme.Panel,.55);ink=c;}
   if(!Enabled){back=Theme.Panel;border=Theme.Border;ink=Theme.Text3;}else if(down)back=Theme.Mix(Color.Black,back,.18);else if(over)back=Tone==Tone.Quiet&&!On?Theme.Hover:Theme.Mix(Color.White,back,.1);
   Draw.Box(g,ClientRectangle,back,Focused&&ShowFocusCues?Theme.BlueText:border);
   int icon=Icon==null?0:Theme.S(14),text=Draw.Width(Text,Font),gap=icon>0&&text>0?Theme.S(6):0,x=Math.Max(Theme.S(6),(Width-icon-gap-text)/2);
   if(icon>0)Icons.Paint(g,Icon,x,(Height-icon)/2,14,ink);Draw.Text(g,Text,Font,new Rectangle(x+icon+gap,0,Math.Max(0,Width-x-icon-gap-Theme.S(4)),Height-1),ink);
  }
 }

 // Switch for one of the program's options. The option itself stays in the original CheckBox.
 public sealed class Toggle:CheckBox {
  readonly CheckBox source;
  public Toggle(string text,CheckBox option){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque,true);
   source=option;AutoSize=false;Text=text;AccessibleName=text;Font=Theme.Ui(13);Cursor=Cursors.Hand;Margin=Theme.Pad(0,0,16,0);Size=new Size(Draw.Width(text,Font)+Theme.S(44),Theme.S(30));
   Checked=option.Checked;option.CheckedChanged+=delegate{Checked=option.Checked;Enabled=option.Enabled;};CheckedChanged+=delegate{if(source.Checked!=Checked)Ui.Try(()=>source.Checked=Checked);if(Checked!=source.Checked)Checked=source.Checked;Invalidate();};
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(Parent==null?Theme.Panel:Parent.BackColor);int w=Theme.S(28),h=Theme.S(16),y=(Height-h)/2,k=h-Theme.S(4);
   Draw.Box(g,new Rectangle(0,y,w,h),Checked?Theme.Mix(Theme.Green,Theme.Panel,.85):Theme.BorderStrong,Focused&&ShowFocusCues?(Color?)Theme.BlueText:null,8);
   Draw.Dot(g,Checked?w-k-Theme.S(3):Theme.S(2),y+Theme.S(2),k,Checked?Theme.Bg:Theme.Text2);
   Draw.Text(g,Text,Font,new Rectangle(w+Theme.S(8),0,Width-w-Theme.S(8),Height),Enabled?Theme.Text:Theme.Text3);
  }
 }

 // Rounded frame around a native text box: selection, clipboard and accessibility stay native.
 // The hint of an empty box is drawn here, in a readable gray. The one from Windows is too dark for this background.
 sealed class HintBox:TextBox {
  public string Hint;
  protected override void WndProc(ref Message m){
   base.WndProc(ref m);if((m.Msg!=0xF&&m.Msg!=0x318)||string.IsNullOrEmpty(Hint)||TextLength>0)return;
   if(m.Msg==0x318)using(var g=Graphics.FromHdc(m.WParam))Paint(g);else using(var g=Graphics.FromHwnd(Handle))Paint(g);
  }
  new void Paint(Graphics g){Draw.Text(g,Hint,Font,new Rectangle(Focused?Theme.S(3):0,0,ClientSize.Width,ClientSize.Height),Theme.Text3);}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 }
 public class TextField:Panel {
  public readonly TextBox Box=new HintBox();string icon;public string Hint;
  public TextField(int width,string hint=null,string symbol=null){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);icon=symbol;Hint=hint;
   Size=new Size(Theme.S(width),Theme.S(30));Margin=Theme.Pad(0,0,8,0);BackColor=Theme.BgAlt;Cursor=Cursors.IBeam;
   Box.BorderStyle=BorderStyle.None;Box.BackColor=Theme.BgAlt;Box.ForeColor=Theme.Text;Box.Font=Theme.Ui(13);Box.AccessibleName=hint;((HintBox)Box).Hint=hint;Controls.Add(Box);
   Box.GotFocus+=delegate{Invalidate();};Box.LostFocus+=delegate{Invalidate();};Box.TextChanged+=delegate{Box.Visible=true;Invalidate();};Click+=delegate{Box.Focus();};Place();
  }
  public override string Text{get{return Box.Text;}set{Box.Text=value;}}
  public void Place(){if(Box==null)return;int left=Theme.S(icon==null?9:28);Box.SetBounds(left,(Height-Box.PreferredHeight)/2,Math.Max(10,Width-left-Theme.S(8)),Box.PreferredHeight);}
  protected override void OnResize(EventArgs e){base.OnResize(e);Place();Invalidate();}
  protected override void OnPaintBackground(PaintEventArgs e){
   var g=e.Graphics;g.Clear(Parent==null?Theme.Panel:Parent.BackColor);Draw.Box(g,ClientRectangle,Theme.BgAlt,Box.Focused?Theme.Blue:Theme.Border);
   if(icon!=null)Icons.Paint(g,icon,Theme.S(9),(Height-Theme.S(13))/2,13,Theme.Text3);
  }
  // The hint is the empty text box itself, tinted, so it never covers what is typed.
 }

 // Editor of one of the program's numbers. The value, its limits and its events stay in the original NumericUpDown.
 // The wheel does nothing here on purpose: scrolling a screen must not change a risk limit.
 public sealed class NumberField:TextField {
  readonly NumericUpDown source;readonly string unit;
  public NumberField(NumericUpDown number,int width=96,string suffix=null):base(width){
   source=number;unit=suffix;Name=number.Name;Box.TextAlign=HorizontalAlignment.Right;Box.Font=Theme.Ui(13,true);Show(null,null);
   source.ValueChanged+=Show;Disposed+=delegate{source.ValueChanged-=Show;};Box.LostFocus+=delegate{Commit();};
   Box.KeyDown+=delegate(object s,KeyEventArgs e){
    if(e.KeyCode==Keys.Enter){Commit();e.SuppressKeyPress=true;}else if(e.KeyCode==Keys.Escape){Show(null,null);e.SuppressKeyPress=true;}
    else if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Down){Commit();decimal v=source.Value+(e.KeyCode==Keys.Up?1:-1);source.Value=Math.Max(source.Minimum,Math.Min(source.Maximum,v));e.SuppressKeyPress=true;}
   };
   Place();Box.Width-=Draw.Width(unit??"",Theme.Ui(11))+Theme.S(unit==null?0:4);
  }
  public decimal Value{get{return source.Value;}}
  protected override void OnResize(EventArgs e){base.OnResize(e);if(Box!=null&&unit!=null)Box.Width-=Draw.Width(unit,Theme.Ui(11))+Theme.S(4);}
  void Show(object s,EventArgs e){Box.Text=source.Value.ToString("0."+new string('#',Math.Max(1,source.DecimalPlaces)),CultureInfo.GetCultureInfo("pt-BR"));}
  internal void Commit(){
   decimal v;string t=Box.Text.Trim().Replace(" ","");t=t.IndexOf(',')>=0&&t.IndexOf('.')>=0?t.Replace(".","").Replace(',','.'):t.Replace(',','.');
   if(decimal.TryParse(t,NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out v)&&v>=source.Minimum&&v<=source.Maximum){v=decimal.Round(v,source.DecimalPlaces);if(v!=source.Value)Ui.Try(()=>source.Value=v);}
   Show(null,null);
  }
  protected override void OnPaintBackground(PaintEventArgs e){base.OnPaintBackground(e);if(unit!=null)Draw.Text(e.Graphics,unit,Theme.Ui(11),new Rectangle(0,0,Width-Theme.S(8),Height),Theme.Text3,2);}
 }

 // Choice of one of the program's lists. The list and its events stay in the original ComboBox.
 public sealed class Picker:Button {
  readonly ComboBox source;bool over;readonly string label;
  public Picker(ComboBox list,int width,string caption=null){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque,true);
   source=list;label=caption;Font=Theme.Ui(13);Size=new Size(Theme.S(width),Theme.S(30));Margin=Theme.Pad(0,0,8,0);Cursor=Cursors.Hand;AccessibleName=caption??"Escolha";
   source.SelectedIndexChanged+=delegate{Invalidate();};Click+=delegate{Open();};
  }
  void Open(){
   var items=source.Items.Cast<object>().Select((x,i)=>(ToolStripItem)Ui.Item(Names.Label(Convert.ToString(x)),()=>source.SelectedIndex=i,i==source.SelectedIndex)).ToArray();
   Ui.Drop(this,Ui.Menu(items),ClientRectangle);
  }
  protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(Parent==null?Theme.Panel:Parent.BackColor);Draw.Box(g,ClientRectangle,over?Theme.Hover:Theme.BgAlt,Focused&&ShowFocusCues?Theme.BlueText:Theme.Border);int x=Theme.S(9);
   if(label!=null){Draw.Text(g,label,Theme.Ui(12),new Rectangle(x,0,Width,Height-1),Theme.Text3);x+=Draw.Width(label,Theme.Ui(12))+Theme.S(6);}
   Draw.Text(g,Names.Label(Convert.ToString(source.SelectedItem)),Font,new Rectangle(x,0,Width-x-Theme.S(24),Height-1),Theme.Text);Icons.Paint(g,"chevron-down",Width-Theme.S(20),(Height-Theme.S(12))/2,12,Theme.Text2);
  }
 }

 // Display names of internal keys. The keys themselves are stored in files and never change.
 public static class Names {
  static readonly Dictionary<string,string> Map=new Dictionary<string,string>{{"Carteira unica","Carteira única"},{"Migracao ND","Migração ND"},{"Historico total","Histórico total"},{"Nao classificado","Não classificado"},{"Politica / noticias","Política / notícias"}};
  public static string Label(string key){string v;return key!=null&&Map.TryGetValue(key,out v)?v:key??"";}
  // The engine stores its reasons without accents, in files that must keep comparing equal. Accents are added only on the screen.
  static readonly string[] Words="concentracao concentração;cotacao cotação;cotacoes cotações;atencao atenção;divergencia divergência;critico crítico;nao não;unica única;minimo mínimo;maximo máximo;maxima máxima;minima mínima;grafica gráfica;grafico gráfico;estrategia estratégia;evidencias evidências;evidencia evidência;vinculos vínculos;sobreposicao sobreposição;indicio indício;destinatarios destinatários;transferencias transferências;padrao padrão;observacao observação;simulacao simulação;simulacoes simulações;posicao posição;posicoes posições;permissoes permissões;distribuicao distribuição;diario diário;configuracao configuração;latencia latência;duplicada duplicada;valida válida;invalidos inválidos;invalida inválida;invalido inválido;saida saída;saidas saídas;credito crédito;confirmacao confirmação;endereco endereço;negocio negócio;preco preço;migracao migração;setup setup;orcamento orçamento;recuperacao recuperação;proveniencia proveniência;previa prévia;contratos contratos;tolerancia tolerância;ultimo último;proxima próxima;esta está;ja já;ate até;apos após;sequencia sequência;exposicao exposição;creator criador".Split(';');
  static readonly Dictionary<string,string> Accents=Words.Select(w=>w.Split(' ')).ToDictionary(w=>w[0],w=>w[1]);static readonly Dictionary<string,string> Said=new Dictionary<string,string>();
  public static string Human(string text){
   string v;if(string.IsNullOrEmpty(text))return "";if(Said.TryGetValue(text,out v))return v;
   v=System.Text.RegularExpressions.Regex.Replace(text,"[A-Za-z]+",m=>{string a;if(!Accents.TryGetValue(m.Value.ToLowerInvariant(),out a))return m.Value;return char.IsUpper(m.Value[0])?char.ToUpperInvariant(a[0])+a.Substring(1):a;});if(v=="COMPRA VIRTUAL")v="Compra simulada executada";if(Said.Count>2000)Said.Clear();return Said[text]=v;
  }
  public static string Plain(string text){return new string((text??"").Normalize(System.Text.NormalizationForm.FormD).Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark).ToArray());}
 }

 // Underlined tabs for the sections of a page. When they do not fit in one line, the ones that are left go to a second line.
 public sealed class SectionTabs:Surface {
  public readonly List<string> Items=new List<string>();int index;public Action<int> Picked;public Func<int,string> Badge;
  public SectionTabs(params string[] names){Items.AddRange(names);Height=Theme.S(34);Dock=DockStyle.Top;BackColor=Theme.Bg;}
  public int Index{get{return index;}set{if(value==index)return;index=value;Invalidate();if(Picked!=null)Picked(value);}}
  protected override void Render(Graphics g){
   int x=0,y=0,line=Theme.S(34);for(int i=0;i<Items.Count;i++){int n=i;string badge=Badge==null?null:Badge(i);int w=Draw.Width(Items[i],Theme.Ui(13,true)),b=badge==null?0:Draw.Width(badge,Theme.Ui(11))+Theme.S(6);if(x>0&&x+w+b+Theme.S(20)>Width){x=0;y+=line;}var box=new Rectangle(x,y,w+b+Theme.S(20),line-1);
    Draw.Text(g,Items[i],Theme.Ui(13,true),new Rectangle(x+Theme.S(10),y,w+2,line-2),i==index?Theme.Text:Hot("t"+i)?Theme.Text:Theme.Text2);
    if(badge!=null)Draw.Text(g,badge,Theme.Ui(11),new Rectangle(x+Theme.S(16)+w,y,b,line-2),Theme.Text3);
    if(i==index)Draw.Fill(g,new Rectangle(x+Theme.S(10),y+line-Theme.S(2),w+b,Theme.S(2)),Theme.Gold);
    Hit(box,"t"+i,()=>Index=n);x+=box.Width;}
   // A picture may not change the size of its own control, so the size changes right after it.
   if(y+line!=Height&&IsHandleCreated&&Width>0)BeginInvoke((Action)(()=>{Height=y+line;}));
   Draw.LineH(g,0,Height-1,Width,Theme.Border);
  }
 }

 // Table for the reports. Same data model as before (DataGridView), new look, own scroll bar and updates that touch only what changed.
 public sealed class Grid:DataGridView {
  sealed class Bar:Surface {
   readonly Grid grid;int grab=-1;public Bar(Grid owner){grid=owner;Width=Theme.S(10);BackColor=Theme.Panel;}
   int View{get{return Math.Max(1,grid.DisplayedRowCount(false));}}
   Rectangle Thumb(){int all=grid.RowCount,view=View;if(all<=view)return Rectangle.Empty;int h=Math.Max(Theme.S(24),Height*view/all),top=Math.Max(0,grid.FirstDisplayedScrollingRowIndex);return new Rectangle(Theme.S(2),(int)((long)(Height-h)*top/Math.Max(1,all-view)),Theme.S(6),h);}
   protected override void Render(Graphics g){var t=Thumb();if(!t.IsEmpty)Draw.Box(g,t,grab>=0?Theme.Text3:Theme.BorderStrong,null,3);}
   protected override void OnMouseDown(MouseEventArgs e){var t=Thumb();if(t.IsEmpty)return;if(t.Contains(t.X,e.Y))grab=e.Y-t.Y;else grid.ScrollRows(e.Y<t.Y?-View:View);Invalidate();}
   protected override void OnMouseMove(MouseEventArgs e){if(grab<0)return;var t=Thumb();int room=Height-t.Height;if(room>0)grid.ScrollTo((int)((long)(e.Y-grab)*(grid.RowCount-View)/room));}
   protected override void OnMouseUp(MouseEventArgs e){grab=-1;Invalidate();}
  }
  readonly Bar bar;public string Empty="Sem registros";
  // Column whose cells work as a button. Empty cells of it do nothing.
  int linkColumn=-1;Action<object> linkClick;public Grid Link(int column,Action<object> click){linkColumn=column;linkClick=click;return this;}
  bool IsLink(int row,int column){return linkClick!=null&&row>=0&&column==linkColumn&&Convert.ToString(Rows[row].Cells[column].Value).Length>0;}
  protected override void OnCellMouseClick(DataGridViewCellMouseEventArgs e){base.OnCellMouseClick(e);if(e.Button==MouseButtons.Left&&IsLink(e.RowIndex,e.ColumnIndex)){object tag=Rows[e.RowIndex].Tag;Ui.Try(()=>linkClick(tag));}}
  protected override void OnCellMouseDoubleClick(DataGridViewCellMouseEventArgs e){if(!IsLink(e.RowIndex,e.ColumnIndex))base.OnCellMouseDoubleClick(e);}
  protected override void OnCellDoubleClick(DataGridViewCellEventArgs e){if(!IsLink(e.RowIndex,e.ColumnIndex))base.OnCellDoubleClick(e);}
  // Click on a header: descending, ascending, original order. Fixed = the order of the rows has a meaning and does not change.
  public bool Fixed;int sortColumn=-1;bool sortUp;IList<GridRow> source;public int SortedBy{get{return sortColumn;}}
  public Grid(params string[] cols){
   DoubleBuffered=true;Dock=DockStyle.Fill;ReadOnly=true;AllowUserToAddRows=AllowUserToDeleteRows=AllowUserToResizeRows=false;RowHeadersVisible=false;SelectionMode=DataGridViewSelectionMode.FullRowSelect;MultiSelect=false;BackgroundColor=Theme.Panel;BorderStyle=BorderStyle.None;
   AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;EnableHeadersVisualStyles=false;ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;ColumnHeadersHeight=Theme.S(30);RowTemplate.Height=Theme.S(30);
   CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;Margin=new Padding(0);ScrollBars=ScrollBars.None;GridColor=Theme.Border;StandardTab=true;
   var c=DefaultCellStyle;c.BackColor=Theme.Panel;c.ForeColor=Theme.Text;c.SelectionBackColor=Theme.Hover;c.SelectionForeColor=Color.Empty;c.Padding=Theme.Pad(8,0,6,0);c.Font=Theme.Ui(12.5);
   var h=ColumnHeadersDefaultCellStyle;h.BackColor=h.SelectionBackColor=Theme.BgAlt;h.ForeColor=h.SelectionForeColor=Theme.Text3;h.Font=Theme.Ui(11.5);h.Padding=Theme.Pad(8,0,0,0);h.WrapMode=DataGridViewTriState.False;
   foreach(var x in cols)Columns.Add(new DataGridViewTextBoxColumn{HeaderText=x,SortMode=DataGridViewColumnSortMode.NotSortable,MinimumWidth=Theme.S(44)});
   if(Columns.Count>0)Columns[Columns.Count-1].DefaultCellStyle.Padding=Theme.Pad(8,0,16,0); // room for the scroll bar
   bar=new Bar(this);Controls.Add(bar);RowsAdded+=delegate{Mark();};RowsRemoved+=delegate{Mark();};Scroll+=delegate{Mark();};
  }
  void Mark(){if(bar!=null)bar.Invalidate();}
  public void SortBy(int column){if(Fixed||source==null||column<0||column>=Columns.Count)return;if(sortColumn!=column){sortColumn=column;sortUp=false;}else if(!sortUp)sortUp=true;else sortColumn=-1;Sync(source);Invalidate();}
  protected override void OnColumnHeaderMouseClick(DataGridViewCellMouseEventArgs e){base.OnColumnHeaderMouseClick(e);if(e.Button==MouseButtons.Left)SortBy(e.ColumnIndex);}
  protected override void OnCellMouseEnter(DataGridViewCellEventArgs e){base.OnCellMouseEnter(e);Cursor=IsLink(e.RowIndex,e.ColumnIndex)||e.RowIndex<0&&e.ColumnIndex>=0&&!Fixed&&source!=null?Cursors.Hand:Cursors.Default;}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);Cursor=Cursors.Default;}
  static readonly System.Text.RegularExpressions.Regex Figure=new System.Text.RegularExpressions.Regex(@"^(?:há )?([+-]?)(?:US?\$|\$)?([+-]?\d[\d,]*(?:\.\d+)?)\s*(K|M|B|%|ms|MB|GB|s|min|m|h|d|mo|a|×)?(?=$|[\s,/|])",System.Text.RegularExpressions.RegexOptions.Compiled);
  // Number behind a formatted text. Null for a text or an unknown value.
  public static double? Number(object value){
   if(value==null)return null;if(value is int||value is long||value is double||value is decimal||value is float)return Convert.ToDouble(value,CultureInfo.InvariantCulture);string s=value.ToString().Trim();var zeros=System.Text.RegularExpressions.Regex.Match(s,"^\\$0\\.0([\u2080-\u2089]+)(\\d+)$");
   if(zeros.Success){int n=0;foreach(char c in zeros.Groups[1].Value)n=n*10+(c-'\u2080');return double.Parse("0."+zeros.Groups[2].Value,CultureInfo.InvariantCulture)*Math.Pow(10,-n);}if(s=="<1m")return 30;
   var m=Figure.Match(s);if(!m.Success)return null;double v;if(!double.TryParse(m.Groups[2].Value,NumberStyles.Any,CultureInfo.InvariantCulture,out v))return null;if(m.Groups[1].Value=="-")v=-v;
   switch(m.Groups[3].Value){case "K":return v*1e3;case "M":return v*1e6;case "B":return v*1e9;case "min":case "m":return v*60;case "h":return v*3600;case "d":return v*86400;case "mo":return v*2592000;case "a":return v*31536000;case "GB":return v*1024;default:return v;}
  }
  static bool Unknown(object v){string s=Convert.ToString(v);return s.Length==0||s==Fmt.None||s=="—"||s=="nunca"||s=="nenhuma"||s=="sem HTTP"||s=="não consultado"||s=="Pendente";}
  // Unknown values stay at the end in both directions: they are not the smallest nor the largest.
  static IList<GridRow> Ordered(IList<GridRow> rows,int column,bool up){
   var known=rows.Where(r=>column<r.Cells.Length&&!Unknown(r.Cells[column])).Select(r=>{double k;return new{Row=r,N=r.Keys!=null&&r.Keys.TryGetValue(column,out k)?k:Number(r.Cells[column]),S=Convert.ToString(r.Cells[column])};}).ToArray();var rest=rows.Where(r=>column>=r.Cells.Length||Unknown(r.Cells[column]));
   var text=StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"),true);var list=known.All(x=>x.N.HasValue)?up?known.OrderBy(x=>x.N.Value):known.OrderByDescending(x=>x.N.Value):up?known.OrderByDescending(x=>x.S,text):known.OrderBy(x=>x.S,text);return list.Select(x=>x.Row).Concat(rest).ToArray();
  }
  protected override void OnResize(EventArgs e){base.OnResize(e);if(bar==null)return;bar.SetBounds(ClientSize.Width-bar.Width,ColumnHeadersHeight,bar.Width,Math.Max(0,ClientSize.Height-ColumnHeadersHeight));bar.BringToFront();bar.Invalidate();}
  internal void ScrollTo(int row){if(RowCount==0)return;int last=Math.Max(0,RowCount-Math.Max(1,DisplayedRowCount(false)));row=Math.Max(0,Math.Min(last,row));if(row!=FirstDisplayedScrollingRowIndex)try{FirstDisplayedScrollingRowIndex=row;}catch(InvalidOperationException){}Mark();}
  internal void ScrollRows(int by){ScrollTo(Math.Max(0,FirstDisplayedScrollingRowIndex)+by);}
  protected override void OnMouseWheel(MouseEventArgs e){ScrollRows(e.Delta>0?-3:3);var h=e as HandledMouseEventArgs;if(h!=null)h.Handled=true;}
  // Selected rows keep the color of each cell, so losses stay red while selected.
  protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e){base.OnCellFormatting(e);e.CellStyle.SelectionForeColor=e.CellStyle.ForeColor;}
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);if(sortColumn>=0&&sortColumn<ColumnCount){var h=GetCellDisplayRectangle(sortColumn,-1,true);int c=h.Right-Theme.S(8),y=h.Y+h.Height/2,k=Theme.S(3);if(h.Width>Theme.S(20)){var mode=e.Graphics.SmoothingMode;e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;e.Graphics.FillPolygon(Theme.Brush(Theme.Gold),sortUp?new[]{new Point(c-k,y+k/2),new Point(c+k,y+k/2),new Point(c,y-k)}:new[]{new Point(c-k,y-k/2),new Point(c+k,y-k/2),new Point(c,y+k)});e.Graphics.SmoothingMode=mode;}}
   if(RowCount>0||string.IsNullOrEmpty(Empty))return;
   Draw.Wrap(e.Graphics,Empty,Theme.Ui(12.5),new Rectangle(Theme.S(12),ColumnHeadersHeight+Theme.S(12),Math.Max(10,Width-Theme.S(24)),Math.Max(0,Height-ColumnHeadersHeight-Theme.S(16))),Theme.Text3);
  }
  public Grid Widths(params int[] weights){for(int i=0;i<weights.Length&&i<Columns.Count;i++)Columns[i].FillWeight=weights[i];return this;}
  public Grid Right(params int[] columns){foreach(int i in columns){Columns[i].DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleRight;Columns[i].HeaderCell.Style.Alignment=DataGridViewContentAlignment.MiddleRight;Columns[i].HeaderCell.Style.Padding=Theme.Pad(0,0,i==Columns.Count-1?16:6,0);}return this;}

  // Replaces the rows without clearing: only different cells are written, the scroll stays and the selection follows its key.
  public int Sync(IList<GridRow> rows){
   source=rows;if(sortColumn>=0)rows=Ordered(rows,sortColumn,sortUp);
   object key=SelectedRows.Count>0?RowKey(SelectedRows[0].Tag):null;int top=FirstDisplayedScrollingRowIndex,written=0;SuspendLayout();
   while(Rows.Count>rows.Count)Rows.RemoveAt(Rows.Count-1);if(Rows.Count<rows.Count)Rows.Add(rows.Count-Rows.Count);
   int pick=-1;for(int i=0;i<rows.Count;i++){
    var item=rows[i];var row=Rows[i];if(!object.ReferenceEquals(row.Tag,item.Tag))row.Tag=item.Tag;if(key!=null&&pick<0&&key.Equals(RowKey(item.Tag)))pick=i;
    for(int c=0;c<item.Cells.Length&&c<Columns.Count;c++){
     var cell=row.Cells[c];if(!object.Equals(cell.Value,item.Cells[c])){cell.Value=item.Cells[c];written++;}
     Color tint;if(item.Tints==null||!item.Tints.TryGetValue(c,out tint))tint=Color.Empty;if(cell.HasStyle?cell.Style.ForeColor!=tint:tint!=Color.Empty)cell.Style.ForeColor=tint;
     string tip=item.Tips!=null&&item.Tips.ContainsKey(c)?item.Tips[c]??"":"";if(cell.ToolTipText!=tip)cell.ToolTipText=tip;
    }
   }
   if(pick>=0){if(!Rows[pick].Selected){ClearSelection();Rows[pick].Selected=true;}}else ClearSelection();
   ResumeLayout();if(top>0)ScrollTo(top);Mark();return written;
  }
  // Marks one row, or none. The table selects its first row by itself when it opens, and that must not look like a choice.
  public void Mark(object key){int at=-1;if(key!=null)for(int i=0;i<Rows.Count&&at<0;i++)if(key.Equals(RowKey(Rows[i].Tag)))at=i;if(at>=0?Rows[at].Selected:SelectedRows.Count==0)return;ClearSelection();if(at>=0)Rows[at].Selected=true;}
  static object RowKey(object tag){var t=tag as Token;if(t!=null)return t.Address;return tag;}
  public void Row(object tag,Color? tint,int column,params object[] cells){int i=Rows.Add(cells);Rows[i].Tag=tag;if(tint.HasValue)Rows[i].Cells[column].Style.ForeColor=tint.Value;}
 }
 public sealed class GridRow {
  public object Tag;public object[] Cells;public Dictionary<int,Color> Tints;public Dictionary<int,string> Tips;public Dictionary<int,double> Keys;
  // Value used to sort this cell, when its text does not carry the order (dates).
  public GridRow Key(int column,double value){if(Keys==null)Keys=new Dictionary<int,double>();Keys[column]=value;return this;}
  public GridRow(object tag,params object[] cells){Tag=tag;Cells=cells;}
  public GridRow Tint(int column,Color c){if(Tints==null)Tints=new Dictionary<int,Color>();Tints[column]=c;return this;}
  public GridRow Tip(int column,string text){if(Tips==null)Tips=new Dictionary<int,string>();Tips[column]=text;return this;}
 }

 // Short notice in the corner. Failures stay longer; the full list stays in the bell of the header.
 public sealed class Toast:Surface {
  readonly Timer timer=new Timer();string text;Color tint;string icon;
  public Toast(){Visible=false;timer.Tick+=delegate{timer.Stop();Visible=false;};Disposed+=delegate{timer.Dispose();};}
  public void Pop(string message,string symbol,Color color,int ms){
   text=message;icon=symbol;tint=color;int max=Theme.S(380),w=Math.Min(max,Draw.Width(message,Theme.Ui(13))+Theme.S(52)),h=Math.Max(Theme.S(40),Draw.WrapHeight(message,Theme.Ui(13),w-Theme.S(50))+Theme.S(20));
   Size=new Size(w,h);if(Parent!=null)Location=new Point(Parent.ClientSize.Width-w-Theme.S(16),Parent.ClientSize.Height-h-Theme.S(44));
   Visible=true;BringToFront();Invalidate();timer.Stop();timer.Interval=ms;timer.Start();
  }
  protected override void Render(Graphics g){
   g.Clear(Theme.Card);g.DrawRectangle(Theme.Pen(Theme.BorderStrong),0,0,Width-1,Height-1);Draw.Fill(g,new Rectangle(0,0,Theme.S(3),Height),tint);if(icon!=null)Icons.Paint(g,icon,Theme.S(14),(Height-Theme.S(16))/2,16,tint);
   Draw.Wrap(g,text,Theme.Ui(13),new Rectangle(Theme.S(40),Theme.S(10),Width-Theme.S(48),Height-Theme.S(14)),Theme.Text);Hit(ClientRectangle,"x",()=>Visible=false);
  }
 }
}

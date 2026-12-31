using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace BNBIntelligence {
 public partial class MainForm {
  // Blocks shared by the pages and dialogs. Colors, fonts and sizes come only from Theme.
  Label L(string text,double size=12){return new Label{Text=text,AutoSize=true,ForeColor=Theme.Text3,Font=Theme.Ui(size),Margin=Theme.Pad(0,9,8,4)};}
  // Short remark beside the name of a page.
  static Label Note(string text){return new Label{Text=text,AutoSize=true,ForeColor=Theme.Text3,Font=Theme.Ui(12.5)};}
  Label Heading(string text){return new Label{Text=text,AutoSize=true,ForeColor=Theme.Text,Font=Theme.Ui(13,true),Margin=Theme.Pad(0,8,16,4)};}
  ActionButton B(string text,Action fn,Tone tone=Tone.Quiet,string icon=null){return new ActionButton(text,fn,tone,icon);}
  // Values of the engine. They never get a window of their own.
  NumericUpDown N(decimal value,decimal maximum,decimal minimum=0,int decimals=2){return new NumericUpDown{Maximum=maximum,Minimum=minimum,Value=value,DecimalPlaces=decimals};}
  static ComboBox Choice(params object[] items){var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};c.Items.AddRange(items);return c;}
  static CheckBox Option(bool on){return new CheckBox{Checked=on};}
  FlowLayoutPanel Strip(params Control[] c){var p=new ToolStripRow{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true,Padding=Theme.Pad(Theme.Gutter,8,12,5),BackColor=Theme.Bg,Margin=new Padding(0)};foreach(var x in c)x.Margin=new Padding(x.Margin.Left,x.Margin.Top,x.Margin.Right,Theme.S(4));p.Controls.AddRange(c);return p;}
  // Row of controls above a table, with a thin line under it. It wraps when the window is narrow.
  sealed class ToolStripRow:FlowLayoutPanel {public bool Rule=true;public ToolStripRow(){DoubleBuffered=true;ResizeRedraw=true;}protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);if(Rule)Draw.LineH(e.Graphics,0,Height-1,Width,Theme.Border);}}
  // Name and commands of the page.
  static PageBar Page(string title,Control[] left,Control[] right,bool chain=false){return new PageBar(title,left,right,chain);}
  RichTextBox R(){var r=new RichTextBox{Dock=DockStyle.Fill,BackColor=Theme.Panel,ForeColor=Theme.Text2,ReadOnly=true,BorderStyle=BorderStyle.None,Font=Theme.Mono(12.5),DetectUrls=false,Margin=new Padding(0)};Theme.DarkScroll(r);return r;}
  static void SetText(RichTextBox box,string text){text=(text??"").Replace("\r\n","\n");if(box!=null&&box.Text!=text)box.Text=text;}
  static Grid G(params string[] cols){return new Grid(cols);}
  // A block of a page. It has no box of its own: the line between two blocks is drawn by the Deck that holds them.
  static Panel Frame(Control inner,int pad=0){var p=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Panel,Padding=pad==0?new Padding(0):Theme.Pad(Theme.Gutter,pad,pad,pad),Margin=new Padding(0)};inner.Dock=DockStyle.Fill;p.Controls.Add(inner);return p;}
  // Fill below, bars above it in the order given.
  static Panel Stack(Control fill,params Control[] bars){var p=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Bg,Margin=new Padding(0)};fill.Dock=DockStyle.Fill;p.Controls.Add(fill);foreach(var b in bars.Reverse()){b.Dock=DockStyle.Top;p.Controls.Add(b);}return p;}
  static Control Gap(int size=8){return new Panel{Dock=DockStyle.Top,Height=Theme.S(size),BackColor=Theme.Bg};}
  public static bool MatchesSearch(Token t,string query){
   var term=(query??"").Trim();return term.Length==0||new[]{t.Symbol,t.Name,t.Address}.Any(x=>x!=null&&x.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);
  }

  // Dark replacements of the system message boxes. Without a visible window they fall back to the log.
  void Say(string text,string title=Brand.Name){if(!IsHandleCreated||!Visible){Log(title+": "+text);return;}Ask(text,title,"Entendi",null);}
  bool Confirm(string text,string title,string yes){return IsHandleCreated&&Visible&&Ask(text,title,yes,"Cancelar");}
  bool Ask(string text,string title,string yes,string no){
   using(var f=new Dialog(title,480,200)){
    int w=Theme.S(448),h=Math.Min(Theme.S(420),Draw.WrapHeight(text,Theme.Ui(13),w)+Theme.S(8));bool tall=h>=Theme.S(420);Control body=tall?(Control)R():new Label{ForeColor=Theme.Text,Font=Theme.Ui(13),UseMnemonic=false};body.Dock=DockStyle.None;body.Text=text;body.Bounds=new Rectangle(Theme.S(16),Theme.S(16),w,h);f.Controls.Add(body);
    var ok=B(yes,delegate{f.DialogResult=DialogResult.OK;},Tone.Primary);ok.Location=new Point(f.ClientSize.Width-ok.Width-Theme.S(16),body.Bottom+Theme.S(12));f.Controls.Add(ok);
    if(no!=null){var cancel=B(no,delegate{f.DialogResult=DialogResult.Cancel;});cancel.Location=new Point(ok.Left-cancel.Width-Theme.S(8),ok.Top);f.Controls.Add(cancel);f.CancelButton=cancel;f.ActiveControl=cancel;}else{f.AcceptButton=ok;f.CancelButton=ok;}
    f.ClientSize=new Size(f.ClientSize.Width,ok.Bottom+Theme.S(16));return f.ShowDialog(this)==DialogResult.OK;}
  }
  static Icon AppIcon(){return Brand.WindowIcon();}

  // Two editors of the same number. Kept for the tests of earlier builds and for the entry value.
  public static void BindAmount(NumericUpDown source,NumericUpDown mirror,Action changed){
   bool syncing=false;
   Action<NumericUpDown,NumericUpDown> sync=(fromBox,toBox)=>{if(syncing)return;syncing=true;try{toBox.Value=fromBox.Value;}finally{syncing=false;}changed();};
   mirror.Value=source.Value;source.ValueChanged+=delegate{sync(source,mirror);};mirror.ValueChanged+=delegate{sync(mirror,source);};
  }
 }
}

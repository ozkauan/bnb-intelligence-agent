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
 public partial class MainForm {
  Label L(string text,int size=10){return new Label{Text=text,AutoSize=true,ForeColor=Muted,Font=new Font("Segoe UI",size),Margin=new Padding(6,8,6,4)};}
  Label Title(string text,int size){return new Label{Text=text,AutoSize=true,ForeColor=TextColor,Font=new Font("Segoe UI",size,FontStyle.Bold),Margin=new Padding(0)};}

  Button B(string text,Action fn,bool primary=false){var b=new Button{Text=text,AutoSize=true,Height=34,MinimumSize=new Size(0,34),Padding=new Padding(10,1,10,1),FlatStyle=FlatStyle.Flat,BackColor=primary?Gold:PanelColor,ForeColor=primary?Bg:TextColor,Margin=new Padding(4),Cursor=Cursors.Hand,Font=new Font("Segoe UI Semibold",9.5f)};b.FlatAppearance.BorderColor=primary?Gold:BorderColor;b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(255,214,111):Color.FromArgb(35,47,63);b.Click+=delegate{try{fn();}catch(Exception e){Log(e.Message);MessageBox.Show(e.Message,"BNB Agent");}};return b;}
  TextBox T(string text="",int width=180){return new TextBox{Text=text,Width=width,BackColor=PanelColor,ForeColor=TextColor,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(4)};}
  NumericUpDown N(decimal value,decimal maximum,decimal minimum=0,int decimals=2){return new NumericUpDown{Maximum=maximum,Minimum=minimum,Value=value,DecimalPlaces=decimals,Increment=decimals==0?1m:.01m,Width=92,BackColor=PanelColor,ForeColor=TextColor,Margin=new Padding(4)};}
  FlowLayoutPanel Flow(params Control[] c){var p=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true,Padding=new Padding(9,3,9,3),BackColor=PanelColor,Margin=new Padding(0,0,0,6)};p.Controls.AddRange(c);return p;}
  RichTextBox R(){return new RichTextBox{Dock=DockStyle.Fill,BackColor=PanelColor,ForeColor=TextColor,ReadOnly=true,BorderStyle=BorderStyle.None,Font=new Font("Consolas",11),DetectUrls=false,Margin=new Padding(0)};}
  DataGridView G(params string[] cols){
   var g=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,BackgroundColor=PanelColor,BorderStyle=BorderStyle.None,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,EnableHeadersVisualStyles=false,ColumnHeadersHeight=37,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing,RowTemplate={Height=36},CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None,Margin=new Padding(0)};
   g.DefaultCellStyle.BackColor=PanelColor;g.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(19,23,31);g.DefaultCellStyle.ForeColor=TextColor;g.DefaultCellStyle.SelectionBackColor=Color.FromArgb(26,53,53);g.DefaultCellStyle.SelectionForeColor=Color.White;g.DefaultCellStyle.Padding=new Padding(8,0,6,0);g.DefaultCellStyle.Font=new Font("Segoe UI",10);
   g.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(24,29,38);g.ColumnHeadersDefaultCellStyle.ForeColor=Muted;g.ColumnHeadersDefaultCellStyle.SelectionBackColor=g.ColumnHeadersDefaultCellStyle.BackColor;g.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI Semibold",9);g.ColumnHeadersDefaultCellStyle.Padding=new Padding(8,0,0,0);g.GridColor=BorderColor;
   foreach(var x in cols)g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=x,SortMode=DataGridViewColumnSortMode.NotSortable,MinimumWidth=45});return g;
  }
  TabPage Page(string title){var p=new TabPage(title){BackColor=Bg,ForeColor=TextColor,Padding=new Padding(12,2,12,10)};tabs.TabPages.Add(p);return p;}
  TextBox marketSearch;
  public static bool MatchesSearch(Token t,string query){
   var term=(query??"").Trim();return term.Length==0||new[]{t.Symbol,t.Name,t.Address}.Any(x=>x!=null&&x.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);
  }
  public static void BindAmount(NumericUpDown source,NumericUpDown mirror,Action changed){
   bool syncing=false;
   Action<NumericUpDown,NumericUpDown> sync=(fromBox,toBox)=>{if(syncing)return;syncing=true;try{toBox.Value=fromBox.Value;}finally{syncing=false;}changed();};
   mirror.Value=source.Value;source.ValueChanged+=delegate{sync(source,mirror);};mirror.ValueChanged+=delegate{sync(mirror,source);};
  }
 }
}

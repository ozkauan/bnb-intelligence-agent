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
  string BookPath(string name){return Path.Combine(folder,name==PortfolioRules.Shared?"paper-v59-shared.json":PaperProfile.Find(name)!=null?"paper-v55-profile-"+Array.IndexOf(ProfileNames,name)+".json":name=="Legado/manual"?"paper.json":"paper-v5-"+Array.IndexOf(StrategyNames,name)+".json");}
  Book LoadBook(string name){try{Directory.CreateDirectory(folder);string path=BookPath(name);if(!File.Exists(path))return new Book{Cash=name==PortfolioRules.Shared?300:100};var value=js.Deserialize<Book>(File.ReadAllText(path));if(value==null||value.Positions==null||value.History==null||value.Cash<0||double.IsNaN(value.Cash))throw new Exception("Livro invalido");if(value.Observations==null)value.Observations=new List<Observation>();if(value.Equity==null)value.Equity=new List<EquityPoint>();LocalTimes(value);return value;}catch(Exception e){storageFault=true;storageIssue="Nao foi possivel ler "+name+": "+e.Message+". Arquivo original preservado.";return new Book();}}
  // JavaScriptSerializer returns UTC. Daily limits and the history grid use the local calendar day.
  static void LocalTimes(Book b){foreach(var h in b.History)if(h!=null)h.Time=h.Time.ToLocalTime();}
  void Atomic(string path,string content){Directory.CreateDirectory(folder);string tmp=path+".tmp";File.WriteAllText(tmp,content);if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);}
  void StorageFailure(Exception e){storageFault=true;storageIssue="Persistencia falhou: "+e.Message;if(autoPaper!=null)autoPaper.Checked=false;Log(storageIssue);}
  string ArchivePath(string name){return name==PortfolioRules.Shared?Path.Combine(folder,"observacoes-v59","carteira-unica"):PaperProfile.Find(name)!=null?Path.Combine(folder,"observacoes-v55","perfil-"+Array.IndexOf(ProfileNames,name)):Path.Combine(folder,"observacoes-v54",name=="Legado/manual"?"manual":"estrategia-"+Array.IndexOf(StrategyNames,name));}
  string LimitsPath(){return Path.Combine(folder,"profile-limits-v59.json");}
  void LoadProfileLimits(){try{if(File.Exists(LimitsPath())){var v=js.Deserialize<ProfileSettings>(File.ReadAllText(LimitsPath()));if(v==null||!v.Valid())throw new Exception("Limites invalidos");limits=v;}}catch(Exception e){storageFault=true;storageIssue="Limites por perfil ilegíveis; arquivo preservado: "+e.Message;}}
  int MaxPositions(string name){return name==PortfolioRules.Shared?limits.SharedMax:limits.Profiles.ContainsKey(name??"")?limits.Profiles[name].MaxPositions:(int)autoMax.Value;}
  string ChosenMode(){return strategyMode==null?PortfolioRules.Lab:Convert.ToString(strategyMode.SelectedItem);}
  string[] ActiveBookNames(){return PortfolioRules.Active(ChosenMode());}
  string BookName(){return books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book)).Key;}
  void RefreshProfileLimits(){if(profileLimitsLabel!=null)profileLimitsLabel.Text=string.Join("  |  ",PaperProfile.All.Select(p=>p.Short+": MC "+USD(limits.Profiles[p.Name].MinMC)+"–"+USD(limits.Profiles[p.Name].MaxMC)+" · "+limits.Profiles[p.Name].MaxPositions+" pos."))+" | unica: "+limits.SharedMax;}
  Dictionary<string,int> durations=StrategyNames.ToDictionary(k=>k,k=>120);
  string DurationPath(){return Path.Combine(folder,"prazos-v60.json");}
  int DurationFor(string setup){int m;return setup!=null&&durations.TryGetValue(setup,out m)?StudyRules.Duration(m):120;}
  void LoadDurations(){try{if(!File.Exists(DurationPath()))return;var d=js.Deserialize<Dictionary<string,int>>(File.ReadAllText(DurationPath()));
   if(d==null||StrategyNames.Any(k=>!d.ContainsKey(k)||StudyRules.Duration(d[k])!=d[k]))throw new Exception("Valores fora do intervalo");
   durations=d;}catch(Exception e){storageFault=true;storageIssue="Prazos ilegíveis, arquivo preservado. "+e.Message;}}
  void EditDurations(){
   using(var dlg=new Form{Text="Prazos por setup • paper",ClientSize=new Size(450,305),BackColor=Bg,ForeColor=TextColor,Font=Font,StartPosition=FormStartPosition.CenterParent,AutoScaleMode=AutoScaleMode.Dpi}){
    var inputs=new Dictionary<string,NumericUpDown>();int y=54;
    dlg.Controls.Add(new Label{Text="Minutos até a saída por tempo (1 a 1440). Só novas entradas.",Left=14,Top=12,Width=420,Height=40});
    foreach(var key in StrategyNames){var field=N(DurationFor(key),1440,1,0);field.Location=new Point(295,y);inputs[key]=field;
     dlg.Controls.Add(new Label{Text=key,Left=16,Top=y+4,AutoSize=true});dlg.Controls.Add(field);y+=42;}
    var save=B("Salvar e pausar Auto Paper",delegate{
     try{var next=inputs.ToDictionary(k=>k.Key,k=>(int)k.Value.Value);Atomic(DurationPath(),js.Serialize(next));autoPaper.Checked=false;CancelQueues("Alteração de prazos");durations=next;CaptureConfiguration();dlg.Close();}
     catch(Exception e){MessageBox.Show(dlg,e.Message);}},true);save.Location=new Point(16,y+8);dlg.Controls.Add(save);dlg.ShowDialog(this);
   }
  }
  void ConfigureProfiles(){
   using(var f=new Form{Text="Limites por perfil • apenas paper",Width=1000,Height=370,StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=TextColor,Font=Font,MinimumSize=new Size(850,320)}){
    var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=6,RowCount=6,Padding=new Padding(12)};for(int i=0;i<6;i++)panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,i==0?20:16));for(int i=0;i<6;i++)panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    string[] heads={"Perfil","MC mín. USD","MC máx. USD","Idade mín. (min)","Idade máx. (min)","Posições máx."};for(int i=0;i<heads.Length;i++)panel.Controls.Add(L(heads[i],9),i,0);
    var rows=new Dictionary<string,NumericUpDown[]>();int r=1;foreach(var p in PaperProfile.All){var q=limits.Profiles[p.Name];panel.Controls.Add(L(p.Name),0,r);var ns=new[]{N((decimal)q.MinMC,1000000000,0,0),N((decimal)q.MaxMC,1000000000,1,0),N((decimal)q.MinAge,5256000,0,0),N((decimal)q.MaxAge,5256000,1,0),N(q.MaxPositions,20,1,0)};foreach(var n in ns){n.Width=120;n.Dock=DockStyle.Fill;}rows[p.Name]=ns;for(int j=0;j<ns.Length;j++)panel.Controls.Add(ns[j],j+1,r);r++;}
    var shared=N(limits.SharedMax,20,1,0);panel.Controls.Add(L("Carteira única: max."),0,4);panel.Controls.Add(shared,1,4);var warning=L("Idade = idade do pool reportada pela fonte. MC/idade desconhecidos bloqueiam novas entradas. Limites são hipóteses de teste.",9);panel.Controls.Add(warning,0,5);panel.SetColumnSpan(warning,6);
    var save=B("Salvar e pausar",delegate{var next=new ProfileSettings{SharedMax=(int)shared.Value};foreach(var x in rows){var a=x.Value;next.Profiles[x.Key]=new ProfileLimits{MinMC=(double)a[0].Value,MaxMC=(double)a[1].Value,MinAge=(double)a[2].Value,MaxAge=(double)a[3].Value,MaxPositions=(int)a[4].Value};}if(!next.Valid()){MessageBox.Show(f,"Revise os limites mínimos e máximos.");return;}try{Atomic(LimitsPath(),js.Serialize(next));autoPaper.Checked=false;CancelQueues("Configuracao de perfis alterada");limits=next;RefreshProfileLimits();CaptureConfiguration();RenderFunnel();f.DialogResult=DialogResult.OK;}catch(Exception e){StorageFailure(e);MessageBox.Show(f,e.Message);}},true);
    f.Controls.Add(panel);f.Controls.Add(Flow(save,B("Cancelar",delegate{f.Close();})));f.ShowDialog(this);
   }
  }
  void SaveBook(){if(storageFault||book==null)return;try{var match=books.FirstOrDefault(x=>object.ReferenceEquals(x.Value,book));if(match.Key!=null){
   var now=DateTime.UtcNow;DateTime last;if(!archiveAttempts.TryGetValue(match.Key,out last)||now-last>=TimeSpan.FromMinutes(10)){
    ObservationArchive.MoveFinished(ArchivePath(match.Key),book.Observations,now);archiveAttempts[match.Key]=now;
   }
   Atomic(BookPath(match.Key),js.Serialize(book));
  }}catch(Exception e){StorageFailure(e);}}
  void SaveAll(){if(storageFault)return;var old=book;try{foreach(var b in books.Values){book=b;SaveBook();}}finally{book=old;}}
  string FramesPath(){return Path.Combine(folder,"replay-v70.ndjson");}
  void LoadFrames(){try{if(File.Exists(FramesPath())){foreach(var line in File.ReadLines(FramesPath())){if(string.IsNullOrWhiteSpace(line))continue;var frame=js.Deserialize<MarketFrame>(line);if(frame==null||frame.Rows==null)throw new Exception("Captura invalida");frames.Add(frame);framesOnDisk++;if(framesOnDisk%1000==0)TrimFrames(frames);}TrimFrames(frames);}}catch(Exception e){storageFault=true;storageIssue="Historico de replay ilegivel, arquivo preservado: "+e.Message;}}
  void SaveFrame(MarketFrame frame){if(storageFault)return;try{Directory.CreateDirectory(folder);File.AppendAllText(FramesPath(),js.Serialize(frame)+Environment.NewLine,new UTF8Encoding(false));framesOnDisk++;
   if(framesOnDisk>frames.Count+2500){string path=FramesPath(),tmp=path+".tmp";using(var writer=new StreamWriter(tmp,false,new UTF8Encoding(false)))foreach(var x in frames)writer.WriteLine(js.Serialize(x));File.Replace(tmp,path,null);framesOnDisk=frames.Count;}
  }catch(Exception e){StorageFailure(e);}}
  void InBook(string name,Action action){Book old=book;string mode=overrideMode;PendingPaper oldPending=pending;try{book=books[name];overrideMode=name;PendingPaper p;pending=queues.TryGetValue(name,out p)?p:null;action();if(pending!=null&&!storageFault&&autoPaper.Checked)queues[name]=pending;else queues.Remove(name);}finally{book=old;overrideMode=mode;pending=oldPending;}}
  bool Held(string address){return books.Values.Any(b=>b.Positions.Any(p=>p.Address==address));}
 }
}

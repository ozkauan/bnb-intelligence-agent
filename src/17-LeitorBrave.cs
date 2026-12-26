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
 public static class BraveReader {
  public static void Open(){string[] paths={Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"BraveSoftware","Brave-Browser","Application","brave.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"BraveSoftware","Brave-Browser","Application","brave.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BraveSoftware","Brave-Browser","Application","brave.exe")};foreach(var p in paths)if(File.Exists(p)){Process.Start(p,"https://axiom.trade/pulse");return;}throw new Exception("Brave nao localizado. Abra https://axiom.trade/pulse manualmente.");}
  public static bool IsPulse(string s){if(string.IsNullOrWhiteSpace(s))return false;Uri u;if(!s.Contains("://"))s="https://"+s;if(!Uri.TryCreate(s,UriKind.Absolute,out u))return false;return u.Scheme=="https"&&u.Host.Equals("axiom.trade",StringComparison.OrdinalIgnoreCase)&&u.IsDefaultPort&&string.IsNullOrEmpty(u.UserInfo)&&(u.AbsolutePath=="/pulse"||u.AbsolutePath=="/pulse/");}
  public static List<string> Read(){var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);bool found=false;foreach(var p in Process.GetProcessesByName("brave")){if(p.MainWindowHandle==IntPtr.Zero)continue;try{var root=AutomationElement.FromHandle(p.MainWindowHandle);if(root==null)continue;bool verified=false;var edits=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));foreach(AutomationElement el in edits){try{string name=el.Current.Name??"";if(!Regex.IsMatch(name,"address and search bar|barra de endere[cç]os|omnibox",RegexOptions.IgnoreCase))continue;object vp;if(el.TryGetCurrentPattern(ValuePattern.Pattern,out vp)&&IsPulse(((ValuePattern)vp).Current.Value)){verified=true;break;}}catch{}}if(!verified)continue;found=true;var doc=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));if(doc==null)continue;var links=doc.FindAll(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text)));foreach(AutomationElement el in links){if(result.Count>=50)break;try{if(el.Current.IsOffscreen)continue;var strings=new List<string>{el.Current.Name??""};if(el.Current.ControlType==ControlType.Hyperlink){object pat;if(el.TryGetCurrentPattern(ValuePattern.Pattern,out pat))strings.Add(((ValuePattern)pat).Current.Value);}foreach(var str in strings)foreach(Match m in Regex.Matches(str??"", @"\b0x[0-9a-fA-F]{40}\b"))result.Add(m.Value.ToLowerInvariant());}catch{}}}catch{}}if(!found)throw new Exception("Nenhuma aba ativa do Brave foi reconhecida como axiom.trade/pulse. Abra Pulse, selecione BNB e tente novamente. O nome acessivel da barra pode variar.");return result.Take(50).ToList();}
 }
}

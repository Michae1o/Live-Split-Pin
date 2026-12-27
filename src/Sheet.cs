using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

// 表和程序各自独立。切换程序时原表不变，换表时回到新表内的布局。
internal sealed partial class Choices
{
    internal string Sheet="",CustomLayout="";
    internal bool HasSheetSetting;
    internal void LoadSheets(XElement root) {
        if((string)root.Attribute("format")=="4"){
            HasSheetSetting=true;
            Sheet=(string)root.Attribute("sheet")??"";
            CustomLayout=(string)root.Attribute("layout")??"";
        }else{
            var old=root.Elements("Timer").FirstOrDefault(t=>Local((string)t.Attribute("splits")));
            if(old!=null){ Sheet=(string)old.Attribute("splits");HasSheetSetting=true; }
            foreach(var item in root.Elements("Timer").Take(12).Reverse()){
                AddRecent((string)item.Attribute("splits"));AddRecent((string)item.Attribute("layout"));
            }
        }
        if(Sheet!="" && (!Local(Sheet)||!TimerChoice.Same(Path.GetExtension(Sheet),".lss")))throw new FormatException();
        if(CustomLayout!="" && (!Local(CustomLayout)||!TimerChoice.Same(Path.GetExtension(CustomLayout),".lsl")))throw new FormatException();
    }
    internal void ChooseSheet(string path) {
        path=path??"";
        if(!TimerChoice.Same(Sheet,path)){
            AddRecent(Sheet); AddRecent(CustomLayout);
            CustomLayout="";
        }
        Sheet=path; HasSheetSetting=true; AddRecent(path);
    }
    internal TimerChoice Target(TimerChoice app) {
        if(app==null)throw new ArgumentException(UiText.Get("AddProgram"));
        var item=app.Copy();
        item.Splits=item.IsLiveSplit?Sheet:"";
        item.Layout=item.IsLiveSplit?CustomLayout:"";
        return item;
    }
}

internal sealed class SheetInfo
{
    public readonly List<string> Names=new List<string>();
    public string Title,Game="",Category="",Linked="",Error="";
    public bool LinkMissing;
    public int Count;
    public string Description {
        get {
            if(Error!="")return Error;
            var parts=new[]{Game,Category,Count>0?UiText.Segments(Count):""}.Where(s=>!string.IsNullOrWhiteSpace(s));
            string value=string.Join("   ·   ",parts);
            return value.Length>0?value:UiText.Get("SheetDefault");
        }
    }
    static string Clean(string text) {
        string value=text.Replace('\n',' ').Replace('\r',' ').Trim();
        return value.Length<=100?value:value.Substring(0,99)+"…";
    }
    internal static SheetInfo Read(string path) {
        var result=new SheetInfo{Title=Path.GetFileName(path)};
        if(!File.Exists(path)){result.Error=UiText.Get("FileMissing");return result;}
        try{
            var opts=new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null,IgnoreComments=true,IgnoreWhitespace=true,MaxCharactersInDocument=134217728 };
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var xml=XmlReader.Create(f,opts)){
                if(xml.MoveToContent()!=XmlNodeType.Element||xml.LocalName!="Run")throw new FormatException();
                bool segments=false;
                while(xml.Read()){
                    if(xml.Depth==1 && xml.LocalName=="Segments")segments=xml.NodeType==XmlNodeType.Element;
                    if(xml.NodeType!=XmlNodeType.Element)continue;
                    if(xml.Depth==2 && segments&&xml.LocalName=="Segment"){
                        result.Count++;
                        if(result.Names.Count<4096)result.Names.Add("");
                    }
                    if(xml.Depth==3 && segments && xml.LocalName=="Name" && result.Count>0 && result.Count<=result.Names.Count)
                        result.Names[result.Count-1]=Clean(xml.ReadString());
                    if(xml.Depth!=1)continue;
                    if(xml.LocalName=="GameName")result.Game=Clean(xml.ReadString());
                    else if(xml.LocalName=="CategoryName")result.Category=Clean(xml.ReadString());
                    else if(xml.LocalName=="LayoutPath"){
                        var loc=xml.ReadString().Trim();
                        if(!string.IsNullOrWhiteSpace(loc)){
                            result.Linked=ResolveLayout(path,loc);
                            result.LinkMissing=result.Linked.Length==0;
                        }
                    }
                }
            }
        }catch(UnauthorizedAccessException){result.Error=UiText.Get("AccessDenied");}
         catch(IOException){result.Error=UiText.Get("ReadError");}
         catch(Exception){result.Error=UiText.Get("InvalidSplits");}
        return result;
    }
    static string ResolveLayout(string sheetPath,string original){
        try {
            var loc=original.Replace('/','\\');
            if(loc.StartsWith(@"\\") || loc.IndexOfAny(Path.GetInvalidPathChars())>=0 ||
               !TimerChoice.Same(Path.GetExtension(loc),".lsl"))return "";
            if(!Path.IsPathRooted(loc))loc=Path.Combine(Path.GetDirectoryName(sheetPath),loc);
            if(loc.Length<4 || loc[1]!=':' || loc[2]!='\\' || loc.IndexOf(':',2)>=0)return "";
            loc=Path.GetFullPath(loc);
            return File.Exists(loc)?loc:"";
        } catch(Exception){return "";}
    }
}
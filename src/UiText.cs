using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Xml.Linq;

// Only UI strings are translated. File names, metadata and timer data stay untouched.
internal static class UiText {
    static readonly Dictionary<string,string[]> Labels=new Dictionary<string,string[]>(StringComparer.Ordinal);
    static readonly string FileName=Path.Combine(Path.GetDirectoryName(Choices.UserFile()),"language.txt");
    internal static bool English {get; private set;}
    internal static event Action Changed;

    static UiText() {
        using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("Strings.xml")) {
            foreach(var row in XElement.Load(source).Elements("s")) {
                Labels.Add((string)row.Attribute("id"),new[]{(string)row.Attribute("zh"),(string)row.Attribute("en")});
            }
        }
        try {English=File.Exists(FileName) && File.ReadAllText(FileName).Trim()=="en";}
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    internal static string Get(string id){ return Labels[id][English?1:0]; }
    internal static string Format(string id,object arg){
        return string.Format(CultureInfo.InvariantCulture,Get(id),arg);
    }
    internal static string Segments(int count){
        return count==1 ? Get("OneSegment") : Format("Nsegments",count);
    }
    internal static string Relabel(string previous){
        if(string.IsNullOrEmpty(previous))return previous;
        foreach(var pair in Labels.Values) if(pair[0]==previous||pair[1]==previous)return pair[English?1:0];
        return previous;
    }
    internal static void Apply(Window window){
        foreach(var item in Labels)window.Resources["Lang_"+item.Key]=item.Value[English?1:0];
    }
    internal static void Toggle(){
        English=!English;
        bool saved=false;
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            File.WriteAllText(FileName,English?"en":"zh-CN",new UTF8Encoding(false));
            saved=true;
        } catch(IOException){}catch(UnauthorizedAccessException){}
        var handler=Changed;
        if(handler!=null)handler();
        if(!saved)MessageBox.Show(Get("SwitchFailed"),"PinSplit",MessageBoxButton.OK,MessageBoxImage.Information);
    }
}
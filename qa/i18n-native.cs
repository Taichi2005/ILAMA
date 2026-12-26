using System;
using System.Globalization;
using System.IO;
using System.Text;

class LanguageFixture {
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    static int Main(string[] args){
        try{
            if(args.Length<3)throw new ArgumentException("mode, expected locale, isolated folder required");
            Check(IlamaLanguage.Isolated,"The fixture must not load the normal profile.");
            Check(IlamaLanguage.Current==args[1],"locale mismatch: "+IlamaLanguage.Current);
            Check(IlamaLanguage.Detect(new CultureInfo("zh-CN"))=="zh-Hans","Simplified Chinese");
            Check(IlamaLanguage.Detect(new CultureInfo("zh-HK"))=="zh-Hant","Traditional Chinese");
            Check(IlamaLanguage.Detect(new CultureInfo("ja-JP"))=="ja","Japanese");
            Check(IlamaLanguage.Detect(new CultureInfo("ko-KR"))=="ko","Korean");
            Check(IlamaLanguage.Detect(new CultureInfo("fr-FR"))=="en","unsupported fallback");
            var source="表示言語を保存できませんでした。";
            var translated=IlamaLanguage.T(source);
            Check(args[1]=="ja"?translated==source:translated!=source,"catalog load failure");
            Check(IlamaLanguage.T("synthetic-fixture-{0}","未翻訳 пользователя 🌙")=="synthetic-fixture-未翻訳 пользователя 🌙","fallback / argument fidelity");
            Check(IlamaLanguage.T("{0} 件を検出",42).Contains("42"),"formatted count");
            if(args[1]=="en"){var one=IlamaLanguage.T("{0} 件を検出",1);Check(one.Contains("1 item")&&!one.Contains("1 items"),"English singular unit");}
            var old=File.ReadAllText(Path.Combine(IlamaLanguage.DataFolder,"language.txt"));
            Check(!IlamaLanguage.SavePreference("../bad-locale"),"non-whitelisted language accepted");
            Check(File.ReadAllText(Path.Combine(IlamaLanguage.DataFolder,"language.txt"))==old,"invalid language changed preference");
            if(args[0]=="save"){
                Check(args.Length==4,"target language");
                Check(IlamaLanguage.SavePreference(args[3]),"saving preference failed");
                Check(IlamaLanguage.Current==args[1],"active locale must remain until restart");
                Check(File.ReadAllText(Path.Combine(IlamaLanguage.DataFolder,"language.txt"))==args[3],"preference file mismatch");
            }
            Console.OutputEncoding=Encoding.UTF8;
            Console.WriteLine("PASS "+args[0]+" "+args[1]+" "+translated);
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
    }
}

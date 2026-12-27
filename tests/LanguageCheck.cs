// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Globalization;
using System.IO;

internal static class LanguageCheck
{
    static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidOperationException(message);
    }

    static int Main()
    {
        string path=Path.GetFullPath(Path.Combine("tests","language-"+Guid.NewGuid().ToString("N")+".txt"));
        try {
            var culture=CultureInfo.CurrentCulture;
            var uiCulture=CultureInfo.CurrentUICulture;
            string current="zh-CN";
            int reads=0;
            Func<string> windows=()=>{reads++;return current;};
            var language=new MeterLanguage(path,windows);
            Check(language.Mode==LanguageMode.System && !language.English && !File.Exists(path),
                "First launch should follow Windows without creating a preference");
            foreach(string name in new[]{"zh","zh-Hans","zh-Hant-TW","zh-HK","ZH-cn"}) {
                current=name;
                Check(!language.Refresh() && !language.English,"Chinese display language "+name);
            }
            current="en-US";
            Check(language.Refresh() && language.English,"Switch system to English");
            foreach(string name in new[]{"en-GB","fr-FR","ja-JP","zhx",null}) {
                current=name;
                Check(!language.Refresh() && language.English,"English fallback "+name);
            }
            current="zh-TW";
            Check(language.Refresh() && !language.English,"Switch system back to Chinese");
            int before=reads;
            foreach(LanguageMode mode in new[]{LanguageMode.English,LanguageMode.Chinese}) {
                bool english=mode==LanguageMode.English;
                current=english?"zh-CN":"de-DE";
                Check(language.Select(mode) && language.Mode==mode && language.English==english,
                    "Immediately apply "+mode);
                language=new MeterLanguage(path,windows);
                Check(language.Mode==mode && language.English==english && !language.Refresh(),"Restore "+mode);
            }
            Check(reads==before,"Manual choices must skip Windows language polling");
            Check(language.Select(LanguageMode.System) && language.English,"Resume Windows language");
            current="zh-Hant";
            language=new MeterLanguage(path,windows);
            Check(language.Mode==LanguageMode.System && !language.English,"Restore system preference");
            foreach(string value in new[]{"unknown","2",""}) {
                File.WriteAllText(path,value);
                language=new MeterLanguage(path,windows);
                Check(language.Mode==LanguageMode.System && !language.English,"Invalid preference "+value);
            }
            // The parent is an existing file, so saving below it must fail even as administrator.
            var blocked=new MeterLanguage(Path.Combine(path,"language.txt"),windows);
            Check(!blocked.Select(LanguageMode.English) && blocked.English,"Keep unsaved selection active");
            Check(culture==CultureInfo.CurrentCulture && uiCulture==CultureInfo.CurrentUICulture,
                "Do not change the thread's culture");
            Console.WriteLine("Language checks passed.");
            return 0;
        } catch(Exception ex) {
            Console.Error.WriteLine(ex.Message);
            return 1;
        } finally { File.Delete(path); }
    }
}

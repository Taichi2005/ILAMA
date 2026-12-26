using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

partial class Luma {
    class Job {
        public string mode{get;set;}
        public double start{get;set;}
        public double end{get;set;}
        public bool official{get;set;}
        public string quality{get;set;}
        public string name,label;
    }
    Job pending;
    string selectedFile="",pendingKey="",lastOutput="";
    bool saving,pendingSave,canceled;
    Process converting;
    CoreWebView2DownloadOperation currentDownload;
    static string[] extensions={".mp4",".m4v",".webm",".mkv",".mov",".avi"};
    static string Tool(string name){
        string dir=Path.Combine(Application.StartupPath,"tools");
        var dirs=new[]{dir}.Concat((Environment.GetEnvironmentVariable("PATH")??"").Split(';'));
        foreach(string d in dirs){
            if(!Path.IsPathRooted(d)||d.StartsWith(@"\\"))continue;
            string f=Path.Combine(d,name+".exe");
            if(File.Exists(f))return f;
        }
        return "";
    }
    string Exports(){
        if(IlamaLanguage.Isolated)return Directory.CreateDirectory(Path.Combine(folder,"exports")).FullName;
        var videos=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        var previous=Path.Combine(videos,"Luma");
        if(Directory.Exists(previous))return previous;
        var legacy=Path.Combine(videos,"イラマ");
        if(Directory.Exists(legacy))return legacy;
        return Directory.CreateDirectory(Path.Combine(videos,"ILAMA")).FullName;
    }
    string SourceKey(){
        return site.Source!=null&&Safe(site.Source.AbsoluteUri)?KeyOf(site.Source.AbsoluteUri):"";
    }
    int playerSecond,playerDuration;
    void ExportMenu(bool online){
        try{
            if(online&&awaitingConfirmation){BlockPlayer();return;}
            if(online)ShowSite(false);
            Post(new {exportMenu=true,official=online,hasSite=SourceKey()!="",pos=playerSecond,duration=playerDuration,localFile=Path.GetFileName(selectedFile),output=Exports(),ffmpeg=Tool("ffmpeg")!="",busy=saving||pendingSave,notice=saveNotice});
            if(online)LoadChoices();
        }catch{Post(new {note=IlamaLanguage.T("ビデオ フォルダーを開けません。書き込み権限を確認してください。")});}
    }
    void PickFile(){
        if(IlamaLanguage.Isolated)return;
        using(var f=new OpenFileDialog{Title=IlamaLanguage.T("動画ファイルを選択"),Filter=IlamaLanguage.T("動画")+"|*.mp4;*.m4v;*.webm;*.mkv;*.mov;*.avi",CheckFileExists=true,RestoreDirectory=true}){
            if(f.ShowDialog()==System.Windows.Forms.DialogResult.OK){
                selectedFile=f.FileName;Post(new {chosen=Path.GetFileName(selectedFile)});
            }
        }
    }
    void Report(string text,bool working){
        if(closed)return;
        saveNotice=text;Post(new {exportStatus=text,working=working});
        if(site.IsVisible)status.Text=text;
    }
    static bool ValidJob(Job j){
        if(j==null)return false;
        return j.mode=="full"||j.mode=="audio"||(j.mode=="clip"&&j.start>=0&&j.end>j.start&&j.end<=359999);
    }
    async void StartJob(string raw){
        if(IlamaLanguage.Isolated)return;
        try{
            if(saving||pendingSave){Report(IlamaLanguage.T("前の保存が終わるまでお待ちください"),true);return;}
            var j=json.Deserialize<Job>(raw);
            if(!ValidJob(j)){Report(IlamaLanguage.T("開始と終了の時刻を確認してください"),false);return;}
            if(j.mode!="full"&&Tool("ffmpeg")==""){Report(IlamaLanguage.T("変換には FFmpeg が必要です。設定後に起動し直してください。"),false);return;}
            canceled=false;
            if(!j.official){
                if(!File.Exists(selectedFile)){Report(IlamaLanguage.T("元の動画を選択してください"),false);return;}
                await ConvertVideo(selectedFile,j,false,Path.GetFileNameWithoutExtension(selectedFile));return;
            }
            await StartTransfer(j);
        }catch{pendingSave=false;pendingTransferOwner=null;Report(IlamaLanguage.T("保存を開始できませんでした。画質を再取得してください。"),false);}
    }
    void Download(object sender,CoreWebView2DownloadStartingEventArgs e){
        if(!pendingSave){e.Cancel=true;return;}
        try{
            // Source-bound permission checks must still match their exact
            // owner until the independent transfer has actually begun.
            if(pendingTransferOwner!=site||pendingKey!=SourceKey()){
                e.Cancel=true;FailPending(IlamaLanguage.T("別のページに移動したため保存待ちを解除しました"));return;
            }
            var op=e.DownloadOperation;
            if(DownloadUrl(op.Uri)==null||op.MimeType.StartsWith("text/")||op.MimeType.Contains("json")){
                e.Cancel=true;pendingSave=false;pendingTransferOwner=null;Report(IlamaLanguage.T("動画ファイルを取得できませんでした。画質を再取得してください。"),false);return;
            }
            string ext=Path.GetExtension(e.ResultFilePath).ToLowerInvariant();
            if(!extensions.Contains(ext)){
                if(op.MimeType=="video/mp4")ext=".mp4";
                else if(op.MimeType=="video/webm")ext=".webm";
                else if(op.MimeType=="application/octet-stream")ext=".mp4";
                else {e.Cancel=true;pendingSave=false;pendingTransferOwner=null;Report(IlamaLanguage.T("取得したファイルの動画形式を確認できません。"),false);return;}
            }
            var j=pending;
            string name=j.name;
            string tmp=Path.Combine(Exports(),"luma-"+Guid.NewGuid().ToString("N")+ext);
            e.ResultFilePath=tmp;e.Handled=true;
            pendingSave=false;pendingTransferOwner=null;saving=true;currentDownload=op;
            Report(IlamaLanguage.T("{0} を取得中…",j.label),true);
            DateTime last=DateTime.UtcNow;
            WatchDownload(op);
            op.BytesReceivedChanged+=(s,a)=>{
                if(closed||currentDownload!=op||(DateTime.UtcNow-last).TotalSeconds<.6)return;
                last=DateTime.UtcNow;
                ulong total=op.TotalBytesToReceive??0;
                saveNotice=j.label+"   "+(op.BytesReceived/1048576.0).ToString("0.0")+" MB"+(total>0?" / "+(total/1048576.0).ToString("0.0")+" MB":"");
                Post(new {exportStatus=saveNotice,working=true,percent=total>0?100.0*op.BytesReceived/total:-1});
            };
            Action finish=async()=>{
                if(currentDownload!=op||closed||op.State==CoreWebView2DownloadState.InProgress)return;
                currentDownload=null;
                if(op.State!=CoreWebView2DownloadState.Completed){
                    saving=false;
                    try{if(File.Exists(tmp))File.Delete(tmp);}catch{}
                    Report(canceled?IlamaLanguage.T("保存を中止しました"):IlamaLanguage.T("取得が中断されました（{0}）。画質を再取得してください。",op.InterruptReason),false);return;
                }
                await ConvertVideo(tmp,j,true,name);
            };
            op.StateChanged+=(s,a)=>finish();
            Dispatcher.BeginInvoke(finish);
        }catch{e.Cancel=true;pendingSave=false;pendingTransferOwner=null;saving=false;Report(IlamaLanguage.T("保存先を確認してください"),false);}
    }
    async void WatchDownload(CoreWebView2DownloadOperation op){
        try{
            long bytes=0;int stalled=0;
            while(!closed&&op==currentDownload){
                await Task.Delay(5000);
                if(closed||op!=currentDownload)return;
                stalled=bytes==op.BytesReceived?stalled+1:0;bytes=op.BytesReceived;
                if(stalled>=12){
                    currentDownload=null;op.Cancel();saving=false;
                    Report(IlamaLanguage.T("通信が60秒間停止しました。画質の再取得後に再試行してください。"),false);
                    return;
                }
            }
        }catch{}
    }
    static string Quote(string path){return "\""+path+"\"";}
    static string Number(double n){return n.ToString("0.###",CultureInfo.InvariantCulture);}
    static string Arguments(string input,string output,Job j){
        string options="-hide_banner -nostdin -loglevel error -n -protocol_whitelist file -f ";
        switch(Path.GetExtension(input).ToLowerInvariant()){
            case ".mkv":case ".webm":options+="matroska";break;
            case ".avi":options+="avi";break;
            default:options+="mov";break;
        }
        if(j.mode=="clip")options+=" -ss "+Number(j.start);
        options+=" -i "+Quote(input);
        if(j.mode=="audio")options+=" -map 0:a:0 -vn -c:a aac -b:a 192k";
        else options+=" -t "+Number(j.end-j.start)+" -map 0:v:0 -map 0:a:0? -vf scale=trunc(iw/2)*2:trunc(ih/2)*2 -c:v libx264 -preset veryfast -crf 18 -pix_fmt yuv420p -c:a aac -b:a 192k";
        return options+" -map_metadata -1 -movflags +faststart "+Quote(output);
    }
    static async Task<bool> HasVideoTrack(string path){
        string probe=Tool("ffprobe");
        if(probe=="")return true; // container signature is still required
        return await Task.Run(()=>{
            using(var proc=Process.Start(new ProcessStartInfo(probe,
                "-v error -protocol_whitelist file -select_streams v:0 -show_entries stream=width,height -of csv=p=0 "+Quote(path)){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
            })){
                var stdout=proc.StandardOutput.ReadToEndAsync();
                var stderr=proc.StandardError.ReadToEndAsync();
                if(!proc.WaitForExit(15000)){proc.Kill();return false;}
                Task.WaitAll(stdout,stderr);
                return proc.ExitCode==0&&System.Text.RegularExpressions.Regex.IsMatch(stdout.Result,@"^[1-9]\d*,[1-9]\d*");
            }
        });
    }
    async Task ConvertVideo(string input,Job j,bool owned,string name){
        saving=true;
        string partial="";bool completed=false;
        try{
            if(canceled)throw new OperationCanceledException();
            if(owned){
                using(var src=File.OpenRead(input)){
                    var header=new byte[16];
                    if(src.Read(header,0,16)<16||!(System.Text.Encoding.ASCII.GetString(header,4,4)=="ftyp"||
                       (header[0]==26&&header[1]==69&&header[2]==223&&header[3]==163)||System.Text.Encoding.ASCII.GetString(header,0,4)=="RIFF")){
                        src.Close();File.Delete(input);
                        Report(IlamaLanguage.T("取得した内容が動画ではありません。画質を再取得してください。"),false);return;
                    }
                }
            }
            if(owned){
                Report(IlamaLanguage.T("映像ファイルを確認中…"),true);
                if(!await HasVideoTrack(input)){
                    File.Delete(input);Report(IlamaLanguage.T("映像トラックを確認できません。画質を再取得してください。"),false);return;
                }
                if(canceled)throw new OperationCanceledException();
            }
            string ext=j.mode=="audio"?".m4a":j.mode=="clip"?".mp4":Path.GetExtension(input);
            string dir=Exports();
            string baseName=name.Substring(0,Math.Min(60,name.Length)).TrimEnd().TrimEnd('.')+(owned?"_"+j.label:"")+"_"+j.mode+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string output=Path.Combine(dir,baseName+ext);
            int number=2;
            while(File.Exists(output))output=Path.Combine(dir,baseName+"_"+(number++)+ext);
            partial=Path.Combine(dir,"."+Guid.NewGuid().ToString("N")+ext);
            if(j.mode=="full"){
                Report(IlamaLanguage.T("全編を保存中…"),true);
                if(owned){
                    File.Move(input,output);
                    completed=true;
                }else{
                    using(var src=new FileStream(input,FileMode.Open,FileAccess.Read,FileShare.Read,131072,true))
                    using(var dst=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true)){
                        var block=new byte[131072];int n;
                        while((n=await src.ReadAsync(block,0,block.Length))>0){
                            if(canceled)throw new OperationCanceledException();
                            await dst.WriteAsync(block,0,n);
                        }
                    }
                }
            }else{
                Report(j.mode=="audio"?IlamaLanguage.T("音声を書き出しています…"):IlamaLanguage.T("指定区間を書き出しています…"),true);
                var start=new ProcessStartInfo(Tool("ffmpeg"),Arguments(input,partial,j)){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true
                };
                using(var proc=Process.Start(start)){
                    converting=proc;
                    await Task.Run(()=>{proc.StandardError.ReadToEnd();proc.WaitForExit();});
                    converting=null;
                    if(canceled)throw new OperationCanceledException();
                    if(proc.ExitCode!=0||!File.Exists(partial)||new FileInfo(partial).Length<1024)throw new InvalidDataException();
                }
            }
            if(canceled)throw new OperationCanceledException();
            if(!completed)File.Move(partial,output);
            lastOutput=output;completed=true;
            Report(IlamaLanguage.T("保存しました　{0}",Path.GetFileName(output)),false);
        }catch(OperationCanceledException){Report(IlamaLanguage.T("保存を中止しました"),false);}
        catch(Exception){
            if(owned&&File.Exists(input)&&!canceled)Report(IlamaLanguage.T("変換に失敗しました。元動画を残しました　{0}",Path.GetFileName(input)),false);
            else Report(IlamaLanguage.T("保存できませんでした。空き容量、区間、映像・音声の有無を確認してください。"),false);
        }finally{
            converting=null;saving=false;
            try{
                if(partial!=""&&File.Exists(partial))File.Delete(partial);
                if(owned&&(canceled||completed)&&File.Exists(input))File.Delete(input);
            }catch{}
        }
    }
    void CancelJob(){
        canceled=true;if(pendingSave){FailPending(IlamaLanguage.T("保存を中止しました"));return;}
        try{if(currentDownload!=null)currentDownload.Cancel();if(converting!=null&&!converting.HasExited)converting.Kill();}catch{}
        if(!saving)Report(IlamaLanguage.T("保存を中止しました"),false);
    }
}

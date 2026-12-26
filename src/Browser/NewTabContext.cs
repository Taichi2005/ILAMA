using System;
using Microsoft.Web.WebView2.Core;

// Only an explicit "open link in new window" menu selection can use this
// preference. The browser's ordinary NewWindowRequested event does not tell
// us whether it came from that menu, a link target, or a page script.
partial class Luma {
    bool PopupOwner(PageTab page,CoreWebView2 w){
        return !closed&&page!=null&&page==activePage&&pages.Contains(page)&&
            page.View!=null&&page.View.IsVisible&&page.View.CoreWebView2==w;
    }
    void OpenOfficialPopup(PageTab source,CoreWebView2 w,string dest,bool background){
        if(!PopupOwner(source,w)||source.Kind!=OfficialTab||!Safe(dest))return;
        // The explicit context command is already outside the WebView event.
        // Do not enqueue a second operation after its source checks.
        if(background){NewPage(OfficialTab,dest,source.Group,background:true);return;}
        Dispatcher.BeginInvoke(new Action(()=>{
            if(PopupOwner(source,w))NewPage(OfficialTab,dest,source.Group);
        }));
    }
    static bool DirectoryPopupEligible(int kind,string uri){
        Uri u;
        return kind>=0&&kind<4&&WebPage(uri,out u)&&u.Host==tabHosts[kind]&&!DetailPath(kind,u);
    }
    void OpenDirectoryPopup(PageTab page,CoreWebView2 w,string uri,bool background){
        int i=page.Kind;
        if(!PopupOwner(page,w)||i<0||i>=4||!CurrentReader(i,page.View))return;
        if(background&&!DirectoryPopupEligible(i,uri))return;
        // Keep the original same-origin / article / special-link logic.
        if(Intercept(i,uri,true))return;
        if(background){NewPage(i,uri,page.Group,background:true);return;}
        int visit=page.Nav.Visit;
        Dispatcher.BeginInvoke(new Action(()=>{
            if(PopupOwner(page,w)&&page.Nav.Visit==visit)
                NewPage(i,uri,page.Group);
        }));
    }
    void AttachLinkMenu(CoreWebView2 w,Func<PageTab> owner,Predicate<string> eligible,Action<PageTab,string,bool> open){
        CoreWebView2ContextMenuItem custom=null;
        string label=null;
        Action pending=null;
        int epoch=0;
        // Never use a time window or a stale link to guess which popup came
        // from a menu. Invalidate on a new menu or any source/navigation change.
        w.NavigationStarting+=(s,e)=>{epoch++;pending=null;};
        w.SourceChanged+=(s,e)=>{epoch++;pending=null;};
        w.ContextMenuRequested+=(s,e)=>{
            int version=++epoch;
            pending=null;
            if(FocusNewTabFromContextMenu)return;
            var source=owner();
            if(!PopupOwner(source,w))return;
            try{
                var target=e.ContextMenuTarget;
                if(!target.HasLinkUri)return;
                string uri=target.LinkUri,from=w.Source;
                int visit=source.Nav.Visit;
                if(!eligible(uri))return;
                var items=e.MenuItems;
                for(int i=0;i<items.Count;i++){
                    var original=items[i];
                    // WebView2's stable, unlocalized command name; retain the
                    // original browser-provided localized label and position.
                    if(original.Name!="openLinkInNewWindow"||!original.IsEnabled||
                       original.Kind!=CoreWebView2ContextMenuItemKind.Command)continue;
                    if(custom==null||label!=original.Label){
                        custom=w.Environment.CreateContextMenuItem(original.Label,null,CoreWebView2ContextMenuItemKind.Command);
                        label=original.Label;
                        var item=custom;
                        custom.CustomItemSelected+=(o,a)=>{
                            if(item!=custom)return;
                            var selected=pending;pending=null;
                            if(selected!=null)Dispatcher.BeginInvoke(selected);
                        };
                    }
                    items.Insert(i,custom);
                    try{items.RemoveAt(i+1);}
                    catch{items.RemoveAt(i);throw;}
                    // Only this selected native menu item may open a background
                    // tab. Cancellation, hidden/disposed tabs and navigation
                    // races cannot accidentally open a new tab.
                    pending=()=>{
                        if(version!=epoch||!PopupOwner(source,w)||owner()!=source||
                           visit!=source.Nav.Visit||from!=w.Source||!eligible(uri))return;
                        open(source,uri,!FocusNewTabFromContextMenu);
                    };
                    break;
                }
            }catch(NotImplementedException){}
             catch(InvalidOperationException){}
             catch(System.Runtime.InteropServices.COMException){}
        };
    }
}

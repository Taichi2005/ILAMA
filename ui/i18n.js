/* Shared source-keyed locale catalog. Do not translate user data or external pages. */
(function(){
  "use strict";
  const languages=new Set(["auto","ja","en","zh-Hans","zh-Hant","ko"]);
  const catalogs=globalThis.ILAMACatalogs||{};
  function detect(code){
    const value=String(code||"").toLowerCase();
    if(value.startsWith("zh"))return /hant|-(tw|hk|mo)(-|$)/.test(value)?"zh-Hant":"zh-Hans";
    if(value.startsWith("ja"))return "ja";
    if(value.startsWith("ko"))return "ko";
    return "en";
  }
  const provided=globalThis.ILAMA_BOOT_LOCALE;
  const locale=languages.has(provided)&&provided!=="auto"?provided:detect(navigator.language);
  const prefs=languages.has(globalThis.ILAMA_BOOT_PREFERENCE)?globalThis.ILAMA_BOOT_PREFERENCE:"auto";
  const formatLocale={"ja":"ja-JP","en":"en-US","zh-Hans":"zh-CN","zh-Hant":"zh-TW","ko":"ko-KR"}[locale];
  const dictionary=locale==="ja"?{}:catalogs[locale]||{};
  const own=Object.prototype.hasOwnProperty;
  const englishUnits={items:"item",pages:"page",candidates:"candidate",posts:"post",sites:"site",creators:"creator",
    frames:"frame",videos:"video",articles:"article",tabs:"tab",likes:"like",times:"time",proxies:"proxy",
    playlists:"playlist",works:"work",details:"detail",types:"type","matching candidates":"matching candidate"};
  function countEnglish(template,args){
    // Only inflect explicit, app-authored count units; never alter user-supplied arguments.
    return template.replace(/(\{(\d+)\}\s+)(matching candidates|items|pages|candidates|posts|sites|creators|frames|videos|articles|tabs|likes|times|proxies|playlists|works|details|types)\b/gi,(whole,prefix,index,word)=>{
      const arg=args[Number(index)];
      if(!(typeof arg==="number"||typeof arg==="string"&&/^1(?:\.0+)?$/.test(arg))||Number(arg)!==1)return whole;
      const single=englishUnits[word.toLowerCase()];
      return prefix+(word[0]===word[0].toUpperCase()?single[0].toUpperCase()+single.slice(1):single);
    });
  }
  function t(source,...args){
    if(typeof source!=="string")return source;
    const found=own.call(dictionary,source)&&typeof dictionary[source]==="string"&&dictionary[source].trim()!=="";
    if(!found&&locale!=="ja"&&globalThis.ILAMA_OFFLINE_TEST&&/[\p{Script=Han}\p{Script=Hiragana}\p{Script=Katakana}]/u.test(source)) {
      (globalThis.ILAMAMissingKeys ||= new Set()).add(source);
    }
    let value=found?dictionary[source]:source;
    if(args.length===0)return value;
    if(locale==="en"&&found)value=countEnglish(value,args);
    return value.replace(/\{(\d+)\}/g,(token,index)=>{
      const i=Number(index);
      if(i>=args.length)return token;
      const arg=args[i];
      return typeof arg==="number"&&locale!=="ja"?new Intl.NumberFormat(formatLocale).format(arg):String(arg??"");
    });
  }
  globalThis.t=t;
  globalThis.uiLocale=()=>formatLocale;
  document.documentElement.lang=locale;
  // Before app.js and the IndexedDB load: the document contains shipped interface text only.
  // Never observe or translate nodes added later, because cards, notes, etc. contain user/site data.
  const attrs=["title","aria-label","placeholder","alt"];
  for(const e of document.querySelectorAll("[title],[aria-label],[placeholder],[alt]")) {
    for(const name of attrs)if(e.hasAttribute(name))e.setAttribute(name,t(e.getAttribute(name)));
  }
  for(const e of document.querySelectorAll("[data-i18n]"))e.textContent=t(e.getAttribute("data-i18n"));
  const walker=document.createTreeWalker(document.body,NodeFilter.SHOW_TEXT,{
    acceptNode(n){
      const p=n.parentElement;
      return p&&!p.closest("script,style,textarea,[data-i18n],#appLanguage option[lang]")&&n.nodeValue.trim()?NodeFilter.FILTER_ACCEPT:NodeFilter.FILTER_REJECT;
    }
  });
  for(let n=walker.nextNode();n;n=walker.nextNode()){
    const raw=n.nodeValue,key=raw.trim();
    if(/\p{Script=Han}|\p{Script=Hiragana}|\p{Script=Katakana}/u.test(key))n.nodeValue=raw.replace(key,()=>t(key));
  }
  const picker=document.getElementById("appLanguage");
  const status=document.getElementById("languageStatus");
  if(!picker)return;
  picker.value=prefs;
  let saved=prefs;
  const announce=msg=>{if(status)status.textContent=msg;};
  const pending= "保存しています…";
  picker.addEventListener("change",()=>{
    if(!languages.has(picker.value)||picker.value===saved)return;
    try{
      picker.disabled=true;
      announce(t(pending));
      chrome.webview.postMessage("language:"+picker.value);
    }catch{
      picker.disabled=false;picker.value=saved;
      announce(t("表示言語を保存できませんでした。"));
    }
  });
  if(globalThis.chrome?.webview)chrome.webview.addEventListener("message",e=>{
    const d=e.data;
    if(!d?.languageState)return;
    picker.disabled=false;
    if(d.languageSaved&&languages.has(d.languagePreference)){
      saved=d.languagePreference;
      picker.value=saved;
      announce(t("表示言語を保存しました。ILAMA を完全に終了し、開き直すと反映されます。"));
    }else{
      picker.value=saved;
      announce(t("表示言語を保存できませんでした。"));
    }
  });
})();

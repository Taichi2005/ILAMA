(function theater(v,mode){
  const key='__lumaTheater'
  const old=window[key]
  if(mode<0){old?.exit();return null}
  if(old&&(!old.v.isConnected||old.path!==location.pathname||v!==old.v||!v.matches(':popover-open'))){old.exit();return null}
  if(!v?.videoWidth||!v.videoHeight||!v.showPopover)return null
  if(!old){
    if(v.hasAttribute('popover')||document.fullscreenElement)return null
    const props=['position','inset','margin','padding','border','background','max-width','max-height','min-width','min-height','width','height','transform','object-fit','box-sizing','opacity','filter','border-radius','clip-path','visibility']
    const saved=props.map(k=>[k,v.style.getPropertyValue(k),v.style.getPropertyPriority(k)])
    const controls=v.controls,style=document.createElement('style')
    style.textContent='video[data-luma-screen]::backdrop{background:black!important}'
    const exit=()=>{
      if(v.matches(':popover-open'))v.hidePopover()
      delete window[key];style.remove();v.removeAttribute('popover');v.removeAttribute('data-luma-screen')
      v.controls=controls
      for(const [k,value,priority] of saved)v.style.setProperty(k,value,priority)
    }
    window[key]={v,exit,path:location.pathname}
    try{
      document.head.append(style)
      v.setAttribute('popover','manual');v.setAttribute('data-luma-screen','')
      v.controls=false
      const values=['fixed','0','auto','0','0','black','none','none','0','0','auto','auto','none','fill','border-box','1','none','0','none','visible']
      props.forEach((k,i)=>v.style.setProperty(k,values[i],'important'))
      v.showPopover()
    }catch{exit();return null}
  }
  const dpi=devicePixelRatio,w=innerWidth*dpi,h=innerHeight*dpi
  const scale=Math.min(w/v.videoWidth,h/v.videoHeight)
  const factor=mode?Math.min(scale,1):scale
  const width=Math.max(1,Math.round(v.videoWidth*factor)),height=Math.max(1,Math.round(v.videoHeight*factor))
  const dims=width+'x'+height+'@'+dpi
  if(window[key].dims!==dims){
    v.style.setProperty('width',width/dpi+'px','important')
    v.style.setProperty('height',height/dpi+'px','important')
    window[key].dims=dims
  }
  const r=v.getBoundingClientRect()
  return {x:Math.round(r.x*dpi),y:Math.round(r.y*dpi),width:Math.round(r.width*dpi),height:Math.round(r.height*dpi),
    w:Math.round(w),h:Math.round(h),dw:Math.round(v.videoWidth*scale),dh:Math.round(v.videoHeight*scale),
    vw:v.videoWidth,vh:v.videoHeight,pos:v.currentTime,duration:Number.isFinite(v.duration)?v.duration:0,
    playing:!v.paused,volume:v.muted?0:v.volume,frames:v.getVideoPlaybackQuality().totalVideoFrames,drops:v.getVideoPlaybackQuality().droppedVideoFrames}
})

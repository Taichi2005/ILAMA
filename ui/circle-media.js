 const hasFilm=f=>/^(mp4|webm|mov|m4v|avi|mkv|wmv|mpg|mpeg|ogv)$/i.test(f)
 function clubMedia(p){
   if(p.is_fanclub_joined===false)return 'removed'
   if(!Array.isArray(p.post_contents))throw Error('structure')
   let kind='other'
   for(const c of p.post_contents){
     const embed=/^https:\/\/(?:[\w-]+\.)?(?:youtube\.com|youtu\.be|vimeo\.com|nicovideo\.jp)\//i.test(c.embed_url)
     if(!embed&&!c.hls_uri&&!/^(video\/|application\/(mp4|x-mpegurl))/i.test(c.content_type)&&!hasFilm(c.filename?.split('.').at(-1)))continue
     if(c.visible_status==='visible')return embed?'embed':'video'
     kind='locked'
   }
   return kind
 }
 function boxMedia(p){
   if(p.isRestricted||!p.body)return 'locked'
   const b=p.body
   if([...(b.files||[]),...Object.values(b.fileMap||{})].some(f=>hasFilm(f.extension)))return 'video'
   if([b.video,...Object.values(b.embedMap||{})].some(e=>/^(youtube|vimeo|nico(video|nico)?)$/i.test(e?.serviceProvider||e?.provider)))return 'embed'
   return 'other'
 }

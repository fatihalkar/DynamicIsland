const assert = require("node:assert/strict");
const vm = require("node:vm");
const script = require("node:fs").readFileSync("MusicBridge/player.js", "utf8");
async function check(spotify) {
  let handler, clicked = 0, liked = false, title = "Example";
  const button = {
    click(){ clicked++; liked=!liked; },
    getAttribute(name) {
      if(name === "aria-label") return liked ? "Remove from Liked Songs" : "Add to Liked Songs";
      if(name === "aria-pressed") return String(liked);
    }
  };
  const renderer = {querySelector:()=>({querySelector:()=>button}),getAttribute:()=>liked?"LIKE":"INDIFFERENT"};
  const bar = {querySelector(q) {
    if(q.includes("artist") || q.startsWith(".byline")) return {textContent:"Artist"};
    if(q.includes("title")) return {textContent:title,href:"https://open.spotify.com/track/123"};
    if(q.includes("renderer")) return renderer;
    if(q.includes("watch")) return {href:"https://music.youtube.com/watch?v=123"};
    return button;
  }};
  vm.runInNewContext(script,{document:{querySelector:()=>bar},location:{hostname:spotify?"open.spotify.com":"music.youtube.com"},
    chrome:{runtime:{onMessage:{addListener:f=>handler=f},sendMessage:async()=>{}}},URL,setInterval,clearInterval});
  const send = message => new Promise(resolve=>handler(message,{},resolve));
  const read = await send({action:"read"});
  assert.equal(read.liked,false);
  const change = {...read,action:"change"};
  title = "Other";
  assert.equal(await send(change),null);
  assert.equal(clicked,0);
  title = "Example";
  const updated = await send(change);
  assert.equal(updated.liked,true);
  assert.equal(await send(change),null);
  assert.equal(clicked,1);
  assert.equal((await send({...updated,action:"change"})).liked,false);
  console.log("PASS",read.service,"changed track, toggle, stale state, remove");
}
Promise.all([check(true),check(false)]);

const cp = require('node:child_process');
const fs = require('node:fs');
const net = require('node:net');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const {key} = require('../MusicBridge/manifest.json');
const id = crypto.createHash('sha256').update(Buffer.from(key,'base64')).digest('hex').slice(0,32)
  .split('').map(x => String.fromCharCode(parseInt(x,16)+97)).join('');
const host = cp.spawn('bin/SpotifyLocal/DynamicIsland.exe',['chrome-extension://'+id+'/','--parent-window=0'],{windowsHide:true});
const timeout=setTimeout(()=>{host.kill();throw Error('timeout')},12000);
host.stderr.pipe(process.stderr);
function write(out, value) {
  const data = Buffer.from(JSON.stringify(value));
  const head = Buffer.alloc(4);
  head.writeUInt32LE(data.length);
  out.write(Buffer.concat([head,data]));
}
function read(stream,cb) {
  let buffer=Buffer.alloc(0);
  stream.on('data', chunk=>{
    buffer=Buffer.concat([buffer,chunk]);
    if(buffer.length>=4 && buffer.length===4+buffer.readUInt32LE()) {
      cb(JSON.parse(buffer.subarray(4)));
      buffer=Buffer.alloc(0);
    }
  });
}
const song={title:"Example", artist:"Test", liked:false, service:"Spotify", key:"test", tab:1};
read(host.stdout, msg=>{
  assert.equal(msg.action,'read');
  write(host.stdin,{id:msg.id,items:[song]});
});
let done=false;
host.on('exit',code=>{clearTimeout(timeout);assert.ok(done && code===0,'host exit '+code)});
write(host.stdin,{browser:'chrome'});
const pipe='\\\\.\\pipe\\DynamicIsland.Music.'+require('node:os').userInfo().username+'.chrome';
function connect(){
  const socket=net.connect(pipe,()=>write(socket,{action:'read'}));
  socket.on('error',e=>{ if(e.code==='ENOENT' && !done) setTimeout(connect,100); else throw e; });
  read(socket, items=>{
    assert.deepEqual(items,[song]); done=true;
    console.log("PASS native message framing and pipe");
    socket.destroy(); host.stdin.end();
  });
}
setTimeout(connect,300);

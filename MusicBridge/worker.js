const url = ["https://open.spotify.com/*", "https://music.youtube.com/*"];
const browser = navigator.userAgent.includes("Edg/") ? "edge" : "chrome";
let port;
async function dispatch(request) {
  const tabs = await chrome.tabs.query({url});
  const items = (await Promise.all(tabs.map(async tab => {
    const info = await chrome.tabs.sendMessage(tab.id, {action:"read"}).catch(() => null);
    return info && {...info, tab:tab.id};
  }))).filter(Boolean);
  if (request.action === "read") return items;
  const match = items.filter(x => x.tab === request.tab && x.key === request.key && x.liked === request.liked);
  if (request.action !== "change" || match.length !== 1) return [];
  const result = await chrome.tabs.sendMessage(request.tab, request);
  return result ? [{...result, tab:request.tab}] : [];
}
async function connect() {
  const tabs = await chrome.tabs.query({url});
  if (!tabs.length) { port?.disconnect(); port = null; return; }
  if (port) return;
  const channel = chrome.runtime.connectNative("com.dynamicisland.music");
  port = channel;
  channel.onDisconnect.addListener(() => {
    if (port === channel) port = null;
    if (chrome.runtime.lastError) console.warn(chrome.runtime.lastError.message);
  });
  channel.postMessage({browser});
  channel.onMessage.addListener(async request => {
    let items = [];
    try { items = await dispatch(request); } catch {}
    if (port === channel) channel.postMessage({id:request.id, items});
  });
}
chrome.runtime.onMessage.addListener((m,s) => { if (m.ready && s.tab) connect(); });
chrome.tabs.onRemoved.addListener(() => { if (port) connect(); });
chrome.tabs.onUpdated.addListener((id,change) => { if (port && change.status === "complete") connect(); });
chrome.runtime.onStartup.addListener(connect);
chrome.runtime.onInstalled.addListener(connect);

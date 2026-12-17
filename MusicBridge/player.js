// Only inspect the persistent player, never recommendation cards or search results.
function currentPlayer() {
  const spotify = location.hostname === "open.spotify.com";
  const bar = document.querySelector(spotify
    ? '[data-testid="now-playing-widget"], [data-testid="now-playing-bar"]'
    : "ytmusic-player-bar");
  if (!bar) return null;
  const text = el => el?.textContent?.trim() || "";
  const title = bar.querySelector(spotify
    ? '[data-testid="context-item-link"], [data-testid="context-item-info-title"] a, a[href*="/track/"]'
    : "yt-formatted-string.title, .title");
  const artist = bar.querySelector(spotify
    ? '[data-testid="context-item-info-artist"], [data-testid="context-item-info-subtitles"], a[href*="/artist/"]'
    : ".byline a, .byline");
  const id = spotify ? title?.href?.match(/\/track\/([a-zA-Z0-9]+)/)?.[1]
    : new URL(bar.querySelector('a[href*="watch?v="]')?.href || location.href).searchParams.get("v");
  if (!text(title) || !text(artist)) return null;
  let button, liked = null;
  if (spotify) {
    button = bar.querySelector('button[data-testid="add-button"],button[data-testid="control-button-heart"],button[aria-label*="Liked Songs"],button[aria-label*="Beğenilen"]');
    const label = button?.getAttribute("aria-label") || "";
    if (/remove from (your )?(liked songs|library)|beğenilen.*(kaldır|çıkar)|kitaplığ.*kaldır/i.test(label)) liked = true;
    else if (/add to (your )?(liked songs|library)|save to your library|beğenilen.*ekle|kitaplığ.*(kaydet|ekle)/i.test(label)) liked = false;
    else if (button?.matches('[data-testid="control-button-heart"][aria-pressed]'))
      liked = button.getAttribute("aria-pressed") === "true";
  } else {
    const renderer = bar.querySelector("ytmusic-like-button-renderer");
    const outer = renderer?.querySelector("#button-shape-like, #like-button, #like");
    button = outer?.querySelector("button") || outer ||
      renderer?.querySelector('button[aria-label^="Like "],button[aria-label="Like"],button[aria-label="Beğen"],button[aria-label*="beğen" i]:not([aria-label*="beğenme" i])');
    const status = renderer?.getAttribute("like-status");
    const pressed = button?.getAttribute("aria-pressed");
    if (status === "LIKE" || pressed === "true") liked = true;
    else if (["INDIFFERENT","DISLIKE"].includes(status) || pressed === "false") liked = false;
  }
  if (!button || button.disabled || button.getAttribute("aria-disabled") === "true" || liked === null) return null;
  const song = text(title), by = text(artist).split(" • ")[0];
  const key = JSON.stringify([location.hostname, id || "", song, by]);
  return {button, info:{key, title:song, artist:by, liked, service:spotify ? "Spotify" : "YouTube Music"}};
}

chrome.runtime.onMessage.addListener((request, sender, reply) => {
  const item = currentPlayer();
  if (request.action === "read") { reply(item?.info || null); return; }
  if (request.action !== "change" || !item || request.key !== item.info.key ||
      item.info.liked !== request.liked) { reply(null); return; }
  item.button.click();
  let tries = 0;
  const timer = setInterval(() => {
    const updated = currentPlayer()?.info;
    if (updated?.key !== request.key || updated.liked !== request.liked || ++tries >= 8) {
      clearInterval(timer);
      reply(updated?.key === request.key && updated.liked !== request.liked ? updated : null);
    }
  }, 180);
  return true;
});

chrome.runtime.sendMessage({ready:true}).catch(() => {});

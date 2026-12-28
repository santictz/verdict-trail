// Draws the picture for shared links and the one of the README from the opening of the landing, on a local HTTP preview. See specs/landing/page.md.
// playwright-cli open http://127.0.0.1:18743/
// playwright-cli run-code "$(cat scripts/landing-share.js)"
// It writes both in output. Move verdict-trail-readme.jpg to docs/design, and verdict-trail-share.jpg to
// landing/verdict-trail-share-<first 8 characters of its SHA-256>.jpg. Write that name in landing/index.html and scripts/landing-preview.mjs,
// where the name before it becomes one more of the earlier addresses if it was published.
async (page) => {
  const root = page.url().split(/[?#]/)[0];
  // The sizes in the styles are the ones of the first. "zoom" makes the text of the other one larger.
  for (const { name, width, height, zoom, art, source } of [
    { name: "share", width: 1200, height: 630, zoom: 1, art: "auto auto -84px -80px; width: 1290px", source: "verdict-trail-blocked.webp" },
    // The same picture with twice the size, because this one needs more than 2000 px.
    { name: "readme", width: 1920, height: 660, zoom: 1.42, art: "-290px auto auto -20px; width: 2060px", source: "verdict-trail-run.webp" },
  ]) {
    await page.setViewportSize({ width, height });
    await page.goto(root);
    await page.addStyleTag({ content: `
      html { overflow: hidden }
      .skip, .bar nav, .pitch p, .go, .tag { display: none }
      .hero { height: ${height}px; min-height: 0 }
      .bar, .pitch { width: auto; margin: 0; padding: 0; position: absolute; left: ${66 * zoom}px }
      .bar { top: ${60 * zoom}px; height: ${90 * zoom}px }
      .bar .brand { font-size: ${84 * zoom}px; gap: ${26 * zoom}px }
      .bar .brand img { width: ${88 * zoom}px; height: ${88 * zoom}px }
      .pitch { top: ${188 * zoom}px }
      .pitch h1 { font-size: ${36 * zoom}px; line-height: 1.2; letter-spacing: -.02em; max-width: 11em }
      .hero .art { inset: ${art}; translate: none; min-height: 0 }
    ` });
    await page.evaluate(async (source) => {
      const picture = document.querySelector(".art img");
      picture.srcset = "";
      picture.src = source;
      await Promise.all([document.fonts.ready, ...[...document.querySelectorAll(".hero img")].map(image => image.decode())]);
    }, source);
    await page.screenshot({ path: `output/verdict-trail-${name}.jpg`, type: "jpeg", quality: 90, animations: "disabled" });
  }
}

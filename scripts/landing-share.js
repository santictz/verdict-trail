// Draws the picture for shared links from the opening of the landing, on a local HTTP preview. See specs/landing/page.md.
// playwright-cli open http://127.0.0.1:18743/
// playwright-cli run-code "$(cat scripts/landing-share.js)"
// It writes output/verdict-trail-share.jpg. Move it to landing/verdict-trail-share-<first 8 characters of its SHA-256>.jpg, and write
// that name in landing/index.html, scripts/landing-preview.mjs and nowhere else.
async (page) => {
  await page.setViewportSize({ width: 1200, height: 630 });
  await page.goto(page.url().split(/[?#]/)[0]);
  await page.addStyleTag({ content: `
    html { overflow: hidden }
    .skip, .bar nav, .pitch p, .go, .tag { display: none }
    .hero { height: 630px; min-height: 0 }
    .bar, .pitch { width: auto; margin: 0; padding: 0; position: absolute; left: 66px }
    .bar { top: 60px; height: 90px }
    .bar .brand { font-size: 84px; gap: 26px }
    .bar .brand img { width: 88px; height: 88px }
    .pitch { top: 188px }
    .pitch h1 { font-size: 36px; line-height: 1.2; letter-spacing: -.02em; max-width: 11em }
    .hero .art { inset: auto auto -84px -80px; translate: none; width: 1290px; min-height: 0 }
  ` });
  await page.evaluate(async () => {
    const picture = document.querySelector(".art img");
    picture.srcset = "";
    await Promise.all([document.fonts.ready, ...[...document.querySelectorAll(".hero img")].map(image => image.decode())]);
  });
  await page.screenshot({ path: "output/verdict-trail-share.jpg", type: "jpeg", quality: 90, animations: "disabled" });
}

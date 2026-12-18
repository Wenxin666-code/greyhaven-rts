// Run with NODE_PATH=.cache/art-tools/node_modules or a local Playwright install.
const fs = require("node:fs");
const path = require("node:path");
const {pathToFileURL} = require("node:url");
const {chromium} = require("playwright");

async function bake() {
  const root = path.resolve(__dirname, "../art/source/shimen-v01");
  const out = path.join(root, "packed");
  fs.mkdirSync(out, {recursive: true});
  const browser = await chromium.launch({
    channel: "msedge", headless: true, args: ["--allow-file-access-from-files"]
  });
  try {
    const page = await browser.newPage();
    page.on("pageerror", console.error);
    await page.goto(pathToFileURL(path.join(root,"index.html")).href);
    const keys = await page.evaluate(() => Object.keys(ShimenMasters));
    for (const key of keys) {
      const {stats,layers,audit} = await page.evaluate(async key => {
        const stats = await BuildingBakeV08.open(key);
        const {base, paint, audit} = BuildingBakeV08.endpoint(false, 640);
        const shadow = shimenShadow(ShimenRoot, ShimenMasters[key]);
        const layers = {"":base,"-shadow":shadow};
        let coated = false;
        ShimenRoot.traverse(node => { if (node.material?.userData.factionPaint) coated = true; });
        if (coated) layers["-paint"] = paint;
        if (key === "warehouse" && audit.paintFraction < .18) throw Error("Too little warehouse paint");
        BuildingBakeV08.close();
        window.ShimenRoot = null;
        return {stats,layers,audit};
      }, key);
      for (const [suffix,bitmap] of Object.entries(layers)) {
        fs.writeFileSync(path.join(out, key+suffix+".png"), Buffer.from(bitmap.split(",")[1], "base64"));
      }
      console.log(key, stats.foundation, stats.triangles, "triangles", audit.bounds, "paint", audit.paintFraction);
    }
  } finally {
    await browser.close();
  }
}
bake().catch(error => {console.error(error); process.exitCode=1;});

# 无线电头像

原画使用内置 image_gen 生成。两张母图均为四列两行，按行依次是许岑、梁绍、陆峥、顾岚、方苓、魏廷、中继站外岗和无署名电台。人物形象供本作界面使用，外观细节不增加剧情设定。

`radio-rest.png` 为原始静帧，`radio-talk.png` 为发音帧，`radio-uniforms.png` 提供阵营服装。打包时按衣领、帽沿和耳机的轮廓取色，两帧沿用相同的服装、原始面部和口型位置。用 Godot 在仓库根目录运行 `godot --headless --path game --script ../scripts/pack-radio.gd` 重新生成游戏使用的 `radio-faces.png`。前两行是静帧，后两行仅替换对应的口部区域。头像外框和电平指示由游戏绘制。

## 静帧提示词

Create ONE finished game texture atlas, 2:1 WIDE LANDSCAPE image. A contiguous, precisely aligned 4-column by 2-row grid, eight EQUAL SQUARE CELLS touching edge to edge. Top row 4 squares, bottom row 4 squares. NO words, letters, digits, symbols, logos, UI, watermarks, frames, lines, margins or gaps. This is the clean texture for an original industrial real-time-strategy game's in-game radio interface. Each cell is a different tight, iconic square head-and-upper-shoulder portrait, filled to its edges with a dark painted desaturated petrol-grey backdrop. Luminous, sculpted, realistic stylized pre-rendered 3D game characters, mature grounded realistic adult facial anatomy, deliberately chiseled planes of skin and hair, beautiful fine creases, field-worn painted metal, tailored utilitarian fabrics. Think high-quality miniature model rendering, sharp and dimensional at tiny scale, NOT pixel art, not anime or cartoon, not glossy movie photos. Muted, cool blue-green shadows, warm key light from upper left, crisp pale rim, strong local contrast. Modern fictional coastal industrial republic. Everyone is Chinese, with diverse distinct features and age. All lips closed at rest, expressive eyes open, clean complete facial silhouettes, no microphone over mouth. Mostly forward facing with slight natural three-quarter angle, eyes toward camera, tops of heads inside frame with 5% clearance, chins at 80%, faces dominate squares. No flags, logos, weapons or real-world insignia.
Top row, left to right:
1. Xu Cen, woman early 30s, composed, observant staff officer. Distinctive neat short jet black side-part bob tucked behind ear, navy blue high-collar field jacket with a clear muted blue shoulder panel, blue radio headset and short mic at cheek. Uncovered head, cool teal background.
2. Liang Shao, grizzled male 49-year-old railway dispatcher, sun-browned face, cropped dark moustache, small square thin steel glasses, distinctive dark railway peaked service cap with dull brass band, golden ochre workwear collar. Wary, calculating. Warm slate backdrop.
3. Lu Zheng, very stern commanding broad-faced man 52, thick eyebrows, clean shaven, short bristled silver-black flat-top hair, blunt jaw, dark field greatcoat with oxblood red collar tabs, no hat. Dark muted iron-red backdrop.
4. Gu Lan, resolute woman around 39, high cheekbones, sharply angled brows, hair swept back tightly, INDUSTRIAL SAFETY GOGGLES PUSHED UP on top of her head like a headband, face uncovered, dust on cheek, miner's rust orange jacket collar. Warm dusty dark slate background.
Bottom row left to right:
1. Fang Ling, serious woman 43, calm and watchful, narrow face, hair in a tied bun with grey streak, dark olive green field coat and muted sage wrap scarf. No headgear. Forest slate backdrop.
2. Wei Ting, older man 58, weather-beaten, neatly trimmed salt and pepper full beard, heavy eyelids, stoic expression, charcoal beret and faded slate purple coat. Cool dark grey backdrop.
3. Relay checkpoint guard, young adult man 24, olive dull rounded steel field helmet, radio earcups, chinstrap, anxious focused, graphite uniform. Desaturated olive backdrop.
4. A single close-up of a rugged analog metal radio receiver, dark blue-grey with brass knobs, square slotted speaker, glowing amber frequency scale without numbers or symbols, same lighting and backdrop, no people.
The regular sprite sheet geometry is essential, exactly 4 columns and 2 rows of full-bleed square illustrations.

## 发音帧提示词

Use case: precise-object-edit. Input image is the resting frame of an in-game radio sprite atlas for an original game. Output the single matching TALKING frame of this very same texture. Keep the identical wide 2:1 canvas, identical 4 by 2 square cell grid, same portraits, precisely registered. CHANGE ONLY the mouths of the seven people to a mid-syllable open mouth expression. For EACH of the seven faces, separate the lips vertically with a natural visible dark gap (about 5% of each square's height), a sliver of upper teeth, as if speaking calmly but firmly on a radio. No smiles or shouting, just an articulate open vowel. All seven mouths must be clearly open. The upper lip and moustache stay in position, lower lip opens. For sprite animation it is essential to leave eye direction, eyes, nose, head rotation, hair, headwear, shoulders, scale, top and bottom edges, positioning, exact lighting and colors, background and all other details completely unchanged, pixel for pixel. Bottom right radio object must stay unchanged. No text, seams, borders or labels.

## 阵营服装配色

使用内置 image_gen，以 `radio-rest.png` 为编辑底图生成 `radio-uniforms.png`。按头像顺序，许岑为蓝色，梁绍为金黄，陆峥为红色，顾岚为绿色，方苓为紫色，魏廷为青色。雾脊外岗沿用第四关敌方识别色，以暗红布料配钢盔。无署名电台仍取原图。

### 服装层生成提示词

Use case: precise-object-edit, a texture atlas for a strategy game. Edit target is the provided 4 column x 2 row radio-rest.png, a single 2:1 landscape contact sheet of seven characters and a radio receiver. Reproduce this same sprite sheet in the same 2:1 proportion, 4 equal columns and 2 equal rows, EXACTLY aligned, edge to edge, no seams or dividers. Strict color edit to the existing clothing only. Pixel registration is critical. Do not change expression, facial features, closed lips, angle, face size, head shape, hair, equipment silhouette, lighting, backdrop or crop. Keep detailed realistic fabric, existing seams, metal, dust, weathering, slight scuffs, rich dark shadows, warm edges and original semi-realistic painted 3D style. Do not add any insignia, words, objects, logos, graphics or stripes. The outfits need large areas of clear saturated team color readable at just 82 pixels. Preserve dark neutrals in the underlayers and the existing metallic trims. NO color cast on the skin or backdrop. Recolor as follows exactly by cell:
Top row, left to right:
1) Woman with black bob and headset: deep marine BLUE jacket with a brighter strong azure BLUE standing collar and both broad shoulder panels (#3e85be), matching blue earcup.
2) Man with glasses and railway cap: distinctive rich golden YELLOW ochre (#d1a133) canvas shoulders and jacket collar. Keep cap charcoal with a wide yellow gold cloth band above visor, brass unchanged.
3) Stern silver flat-top man: turn the broad upper lapels, shoulder cloth and collar of his black greatcoat into deep military RED (#b84233), brighter scarlet red collar tabs, retain charcoal inner shirt, old brass buttons.
4) Woman with goggles on top of head: replace ALL orange outer jacket and collar with a bold LEAF GREEN work jacket (#4a9252), worn lighter green edges, charcoal undershirt, keep her industrial goggles.
Bottom row, left to right:
1) Woman with bun: unmistakable rich PURPLE woven scarf (#8955b1) with violet-plum coat shoulders and lapels, keep the fabric weave.
2) Man with grey beard: saturated ocean TEAL turquoise (#27aca6) wool beret and dark teal coat with lighter turquoise collar and shoulders, charcoal undershirt.
3) Young man with helmet: keep dark graphite helmet and straps, deep maroon red fabric collar with iron-red shoulder cloth, restrained.
4) Original radio receiver completely unchanged.
Critical: the eight same original cells in same order, static portraits closed mouths, no text or framing, output a single wide 2:1 sheet.

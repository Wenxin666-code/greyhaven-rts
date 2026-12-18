using Greyhaven;
using System;
using System.Linq;

// Text and exposure windows from 第六关-雾脊高地-自然对白-Gemini.md.
// Only scalar timing/branch state goes into saves. The script itself is immutable.
internal sealed partial class HighlandSequence
{
    private sealed record Cue(float From, float Until, RadioFace Face, string SpeakerName, string Words,
        string Status = null, int Side = 0, string Strike = null, string Empty = null, string StrikeEmpty = null, string NoStrike = null);
    private static readonly Cue[] Arrival = [
        new(1, 9, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "梁绍的车队过平交口了，咱们跟紧点上山。贺峻肯定不会干看着，上了山顶就得早做防备。"),
        new(10.5f, 19.5f, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "到山顶了。东西各有一道院口，西坡有三口油田，还有封存旧炮。先展开基地，准备抢修发射台和炮位！"),
        new(27.4f, 32.55f, RadioFace.Liang, "无线电 · 梁绍 / 铁轨运输卫队", "八车货都卸在场坪里了。器材、油料和给养点清楚，没问题就签字吧。"),
        new(32.8f, 36.8f, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "货单我都核对过了，一件没少。老梁，这趟多谢你了。"),
        new(37, 42.3f, RadioFace.Liang, "无线电 · 梁绍 / 铁轨运输卫队", "签收单我拿好了，空车队这就下山。货送到位了，石门那笔账咱们两清。"),
        new(42.6f, 50.3f, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "趁天黑抓紧干活！工程班借着旧炮位把三座巨炮架起来，另一队去接通油田，先把发射台抢修起来。"),
        new(51, 59.5f, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "熬了一整宿，三座巨炮总算立住了，油田也能稳定补军费了。天快亮了，发射台还得接着修一阵。"),
        new(61, 68.5f, RadioFace.He, "无线电 · 贺峻 / 司令部副司令", "各部注意。先遣队掐断通信、伪造调度令，昨晚又在山顶架炮修发射台。立刻给我封山！"),
        new(69.5f, 74, RadioFace.Liang, "无线电 · 梁绍 / 铁轨运输卫队", "外站扣着的车皮和油得放回来。山口我先帮你封着。"),
        new(74.8f, 79.8f, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "梁绍把山口封了！五家正在山下搭基地，准备守住发射台！")
    ];
    private static readonly Cue[] Battle = [
        new(6, 17, RadioFace.Liang, "无线电 · 梁绍 / 铁轨运输卫队", "许岑，把发射台停了吧。外站扣着的车皮和油，贺峻答应放回来。你们现在下山，我绝不拦着。", "梁绍封住山口，要求停机。"),
        new(21, 31, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "老梁，昨晚你才刚帮我们运完货！043你在石门自己核过，转头就替贺峻封路？"),
        new(35, 46, RadioFace.Liang, "无线电 · 梁绍 / 铁轨运输卫队", "送完货咱们就两清了。我就只核过043，你们连夜架炮，真开机发新的停运令，铁路可赌不起！"),
        new(51, 63, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "停了发射台，这笔账就永远对不上了。先守好油田，把东西院口和值班房都卡死！", "布防东西院口与值班房。"),
        new(75, 87, RadioFace.Liang, "无线电 · 梁绍 / 铁轨运输卫队", "既然你们不肯停机，山口我就放行了。五家部队已经各自出营进山，趁他们拐上山路前关机还来得及。", "五家部队各自进山。", 3, "既然你们不肯停机，山口我就放行了。石门的账算两清，可盆地那发导弹的账我还记着呢。"),
        new(92, 103, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "山脚五家都各自出兵并肩压上来了！山下还在继续搭基地、拉人马，盯紧盘山路！"),
        new(360, 376, RadioFace.Lu, "无线电 · 陆峥 / 北线驻防军", "贺峻果然没说错，你们一路伪造调度令、强抢道口！北线刚批下来的油和车皮，别想给搅黄了！", null, 1, "在盆地炸平我北线营地，现在还想开机搅黄刚批的油和车皮？今天就在山顶一块算账！"),
        new(384, 400, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "石门那会儿，你是拿油料换白石的运力。现在贺峻批给你油和车皮，那他给顾岚又许了什么？"),
        new(408, 426, RadioFace.Gu, "无线电 · 顾岚 / 白石矿务警卫队", "少在这儿挑拨离间！贺副司令保了白石矿列直发灰港，回程还能捎回油料和备件，我们井下可等不起！", null, 2, "少在这儿挑拨！你们在盆地砸了我白石的营地，贺副司令保了矿列发灰港和备件，今天别想开机！"),
        new(434, 448, RadioFace.Lu, "无线电 · 陆峥 / 北线驻防军", "外头车皮够不够用，砸了你们那座破发射台我们自己算账，少在这儿挑拨！"),
        new(580, 596, RadioFace.Fang, "无线电 · 方苓 / 南岸地方防卫队", "贺峻的通报说，你们一开机就要发全线征车令。各镇眼看就要断粮了，运粮车绝不能被收走！", null, 4, "盆地才刚挨过你们的重火力，通报又说开机要征运粮车，南岸绝不能赌这一把！"),
        new(604, 620, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "我们根本不征车！只播雾脊中继站的原始底档和断线指令，让南堤值班房自己翻值班簿核对！"),
        new(628, 640, RadioFace.Fang, "无线电 · 方苓 / 南岸地方防卫队", "打仗那会儿，这种空话我听够了。真等你们把车征走就晚了，先停机！"),
        new(760, 776, RadioFace.Wei, "无线电 · 魏廷 / 边境独立旅", "少跟我扯什么底档。贺峻答应给块长驻地，能领给养也能修车。交出山顶，独立旅立刻就退。", null, 5, "盆地折了我半座营地，这笔账先挂着。贺峻答应给长驻地，交出山顶，独立旅就退。"),
        new(784, 798, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "各家要的车皮他都凑不齐，拿什么给你划长驻地？全都是画出来的空头支票。"),
        new(806, 816, RadioFace.Wei, "无线电 · 魏廷 / 边境独立旅", "兑不兑现是以后的事。眼下，我得先把筹码抓在手里。"),
        new(936, 952, RadioFace.Liang, "无线电 · 梁绍 / 铁轨运输卫队", "贺峻连重型导弹车都拉到山脚来了？刚才那一发炸下来，连盘山路上的石头都在跟着抖！", null, NoStrike: "山顶那三座巨炮总算全打哑了！可咱们山下的伤亡也够惨的，再耗下去谁都受不了。"),
        new(960, 976, RadioFace.Fang, "无线电 · 方苓 / 南岸地方防卫队", "当初说好只封山逼他们关机，怎么连重型导弹都打出来了？真要砸偏半步，山下可全是民居！", null, NoStrike: "炮位是拔干净了，可山顶还在硬扛。再这么往上填人，各镇带出来的队伍快折光了！"),
        new(984, 998, RadioFace.Lu, "无线电 · 陆峥 / 北线驻防军", "少在这儿婆婆妈妈的！山顶巨炮拔掉一座，他们防线松了，趁现在全线压上去！", null, NoStrike: "少在这儿啰嗦！三座巨炮全没了，他们院口挡不住，趁现在全线压上去！"),
        new(1024, 1040, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "嘴上是说不通了。天线刚转起来，马上就能开机联播，大家咬牙死守院口！", "天线转动，即将开机。"),
        new(1080, 1100, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "发射台通了！司令部和沿岸各站都听清楚：长途通信是九点半才断的，现在播发中继站底档，各道口快翻值班簿核对！", "发射台开播，正在发底档。"),
        new(1176, 1192, RadioFace.He, "无线电 · 贺峻 / 司令部副司令", "高地强行开机了！播出来的全是他们自己编的假底档，别听他们胡扯，压上去把发射台砸了！"),
        new(1200, 1216, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "真要是编的假底档，你急着砸发射台干什么？等发完了，就把五个道口接进公频，当众念值班簿！"),
        new(1224, 1240, RadioFace.He, "无线电 · 贺峻 / 司令部副司令", "别听这帮人故意拖延！全线停运一天谁都亏不起，答应各家的油料和车皮照旧，全线压上去！"),
        new(1380, 1396, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "山下在拿大功率电台干扰频率，有几段信号传断了！天线正在重新补传，大家再扛一阵！", "信号受干扰，正在补传。"),
        new(1424, 1438, RadioFace.Gu, "无线电 · 顾岚 / 白石矿务警卫队", "都少吵吵！白石道口收到多少先翻值班簿核对，自己人没出声前，白石照打不误！"),
        new(1500, 1516, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "五份底档和断线指令全都发齐了！山下大部队想赶在各站回话前砸毁发射台，顶住这一阵！", "底档发齐，敌军猛扑。"),
        new(1524, 1536, RadioFace.Liang, "无线电 · 梁绍 / 铁轨运输卫队", "折返道岔那边收齐了。等道口接进公频，自己人出了声，我先停火。"),
        new(1544, 1552, RadioFace.Lu, "无线电 · 陆峥 / 北线驻防军", "要停你自己停！北坡道口没开口，北线照打！"),
        new(1560, 1576, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "五个道口的值班台都接进公频了！谁开口说话，司令部和五家都听得清清楚楚！守住发射台！", "五处道口接入公频。"),
        new(1600, 1616, RadioFace.Receiver, "无线电 · 折返道岔值班台", "梁调度，那晚是我当班！21:12收到的043号令，让封死道岔、扣下空车皮，没复令不准交。"),
        new(1624, 1632, RadioFace.Receiver, "无线电 · 折返道岔值班台", "我刚想回电问复令，九点半线就断了！"),
        new(1640, 1658, RadioFace.Liang, "无线电 · 梁绍 / 铁轨运输卫队", "值班簿对上了，043确实不假。再打下去别家怎么扣的车都听不清，铁轨卫队先撤，听南堤怎么报！", "铁轨卫队停火撤离。", 3, "值班簿对上了，043确实不假。再打别家怎么扣的车都听不清，盆地的账另算，铁轨卫队先撤！", "值班簿对上了，043确实不假。再打下去别家扣车的事都听不清，我车队不再进山，听南堤怎么报！", "值班簿对上了，043确实不假。盆地那笔账咱们另算，铁轨车队不再进山了，先听南堤怎么报！"),
        new(1670, 1682, RadioFace.Fang, "无线电 · 方苓 / 南岸地方防卫队", "老梁真把人撤了？南堤值班房，快把那晚的值班簿翻出来，一字别漏！"),
        new(1710, 1726, RadioFace.Receiver, "无线电 · 南堤道口值班台", "方队长，全对上了！21:15收到044号令，叫我立刻停止接车，把补给列车全押在折返道岔！"),
        new(1734, 1742, RadioFace.Receiver, "无线电 · 南堤道口值班台", "各镇急着等粮，我却照着它白拦了一宿！"),
        new(1750, 1768, RadioFace.Fang, "无线电 · 方苓 / 南岸地方防卫队", "043刚把道岔锁死，三分钟后044偏要把补给车往里押！这糊弄谁呢，南岸防卫队停火，撤下山去！", "南岸防卫队停火撤离。", 4, "043刚锁道岔，044就往里押车——高地没撒谎！盆地的账我记着，可不替假话拼命，南岸撤下山！", "043刚把道岔锁死，三分钟后044偏要把补给车往里押！糊弄谁呢，南岸的人不再进山了！", "043刚锁道岔，044就往里押车——高地没撒谎！盆地的账我记着，南岸原地止步，不再进山！"),
        new(1780, 1796, RadioFace.He, "无线电 · 贺峻 / 司令部副司令", "那俩道口早被先遣队通了气！独立旅、白石、北线别停，许给你们的油料、车皮和驻地照算！"),
        new(1820, 1836, RadioFace.Receiver, "无线电 · 石门东道口值班台", "旅长，东口对上了！21:18收到045号令，让我封住道口扣下列车，把燃料和货单逐项登记。"),
        new(1844, 1852, RadioFace.Receiver, "无线电 · 石门东道口值班台", "我把货单抄完干等复令，十二分钟后线就断了！"),
        new(1860, 1878, RadioFace.Wei, "无线电 · 魏廷 / 边境独立旅", "21:18还在九点半前头。贺峻这套话圆不上了，他答应的长驻地怕也悬了。独立旅，撤出山路。", "独立旅停火撤离。", 5, "21:18还在九点半前头，贺峻靠不住，长驻地也悬了。盆地的账先挂着，独立旅撤出山路。", "21:18还在九点半前头。贺峻这套话圆不上了，他答应的长驻地怕也悬了。独立旅停止派兵。", "21:18还在九点半前头，贺峻靠不住，长驻地也悬了。盆地的账先挂着，独立旅停止派兵。"),
        new(1890, 1904, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "三家都已经撤了！白石、北线，前头三份记录全对上了，你们还要替贺峻卖命吗？"),
        new(1940, 1956, RadioFace.Receiver, "无线电 · 白石装矿道口值班台", "顾队，21:09的042号令对上了：让矿列照原来的通行单过北坡去石门，沿线各站不准截留！"),
        new(1964, 1972, RadioFace.Receiver, "无线电 · 白石装矿道口值班台", "我照调度令放的车，弟兄出门就撞枪口上了！"),
        new(1980, 1998, RadioFace.Gu, "无线电 · 顾岚 / 白石矿务警卫队", "陆峥，听清没有？21:09的042写着原通行单有效！白石撤下山——你问问北坡，041到底怎么写的！", "白石警卫队停火撤离。", 2, "陆峥，听见没，21:09原通行单有效！盆地导弹的账另算，白石撤下山——你去问北坡041！", "陆峥，你听清没有？21:09原通行单有效！白石停止派车——你去问北坡，041到底怎么写的！", "陆峥，21:09原通行单有效！盆地导弹的账另算，白石不再进山——你去问北坡041怎么写的！"),
        new(2006, 2020, RadioFace.He, "无线电 · 贺峻 / 司令部副司令", "陆峥，别查041了！先把山顶发射台砸了，北线的油和车皮我马上给你放行！"),
        new(2028, 2044, RadioFace.Lu, "无线电 · 陆峥 / 北线驻防军", "白石刚把042念完，你拦着我查自家道口干什么！北坡值班房，给我念041，查清楚是谁签的！"),
        new(2070, 2090, RadioFace.Receiver, "无线电 · 北坡道口值班台", "司令，21:06收到041号令，要我们封闭正线、扣留列车，还写明白石的原通行单作废。三分钟后矿列就顶上了卡口！", "北坡道口已核对041。"),
        new(2100, 2122, RadioFace.Receiver, "无线电 · 北坡道口值班台", "中继站底档全核完了，我看得后背发凉——这五份调度令全都是贺峻签的字，发完以后，他才下令掐断了长途通信！", "签发与断线已核实。"),
        new(2132, 2148, RadioFace.Lu, "无线电 · 陆峥 / 北线驻防军", "拿我北线当枪使，从灰港一路把我们耍到雾脊山顶！传令下去，北线全线停火，立刻撤离！", "北线停火撤离。", 1, "拿我北线当枪使，一路耍到雾脊山顶！盆地的账另算，传令下去，北线全线停火撤离！", "拿我北线当枪使，从灰港一路耍到山顶！北线各队原地止步，谁也不许再进山！", "拿我北线当枪使！盆地那笔账咱们另算，北线各队原地止步，不再进山！")
    ];
    private static readonly Cue[] Missile = [
        new(0.5f, 7.5f, RadioFace.He, "无线电 · 贺峻 / 司令部副司令", "打了半天还啃不下来？拨给你们一辆重型导弹车，先把山顶的巨炮敲掉一座！", "敌方部署重型导弹车。"),
        new(8.5f, 14.5f, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "山下有和盆地同型的重型导弹车！已经点火，冲咱们山顶巨炮来的！", "敌方重型导弹升空！"),
        new(16.5f, 23.5f, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "整座巨炮一下就没了……贺峻连重型导弹都敢放给山下，快稳住周边，把缺口补上！", "山顶巨炮遭导弹摧毁！")
    ];
    private static readonly Cue[] Withdrawal = [
        new(0.5f, 6, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "炮停了，各家部队都在往山下退。公频先别关，把这笔账当面算清。"),
        new(6.5f, 12.5f, RadioFace.Lu, "无线电 · 陆峥 / 北线驻防军", "北线退到山脚了。拿041和042把我们当猴耍，贺峻，你出来说话！"),
        new(13, 19.5f, RadioFace.Gu, "无线电 · 顾岚 / 白石矿务警卫队", "答应给我备件，给北线批油和车皮，还扣着老梁的空车——哪来这么多车？"),
        new(20.5f, 27, RadioFace.Liang, "无线电 · 梁绍 / 铁轨运输卫队", "发互相打架的调度令，再断线卡死车皮和油料，就是逼各家交出排车权！"),
        new(28, 36.5f, RadioFace.He, "无线电 · 贺峻 / 司令部副司令", "五家各占一段路，你们谁听过司令部协调？不把车皮和油料收拢到一块管，这停火协议撑不过半年！"),
        new(37.5f, 45, RadioFace.He, "无线电 · 贺峻 / 司令部副司令", "外站扣着的车皮和油，可都压在我的签字条子底下！真动了我，看你们明天拿什么发车！"),
        new(46, 51.5f, RadioFace.Wei, "无线电 · 魏廷 / 边境独立旅", "好大的口气。司令部可都在公频里听着呢，这笔账怎么算？"),
        new(52.5f, 60, RadioFace.Receiver, "无线电 · 司令部值班台", "司令部台账里没有这些批文。先遣队的冤情已经查清，贺峻的指令全部撤销，就地免职收押！"),
        new(61.5f, 71, RadioFace.Receiver, "旁白", "当晚，司令部的复令传遍了沿线各站。外站扣留的车皮和存油陆续解封，僵持多日的局面终于松动下来。"),
        new(72, 81.5f, RadioFace.Receiver, "旁白", "五家随后签下长期复通协议：兵权和排车照旧独立，粮食、矿石和油料按表轮流发运，独立旅也能进站补给修车。"),
        new(82.5f, 89.5f, RadioFace.Fang, "无线电 · 方苓 / 南岸地方防卫队", "这份排车表五家都认，南岸签字。不过沿线打坏的道口和公路，司令部得负责修好。", null),
        new(90.5f, 96.5f, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "司令部认这笔账，工程班已经出发去沿线抢修了。这份协议，落定了！", null),
        new(97.5f, 105.5f, RadioFace.Receiver, "旁白", "雾脊高地的硝烟渐渐散去。几天后，石门货场重新亮起绿灯，头一班联运列车已经编组完毕。"),
        new(106.5f, 113, RadioFace.Liang, "无线电 · 梁绍 / 铁轨运输卫队", "石门货场编组齐了！粮车、矿车和油罐全都挂好了，正线绿灯，准备发车！"),
        new(113.5f, 118.5f, RadioFace.Receiver, "旁白", "一声汽笛响起，头一班货运列车缓缓驶离石门，开向盆地。"),
        new(119.5f, 124.5f, RadioFace.Fang, "无线电 · 方苓 / 南岸地方防卫队", "粮食和矿石全都倒上货车了，正稳稳开过河湾大桥！"),
        new(125, 129.5f, RadioFace.Receiver, "旁白", "曾经被封死的河湾大桥，如今重新响起了平稳的车声。"),
        new(131, 137, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "呼叫灰港调度，石门发出的头一班货车刚过河湾，正开进港区！"),
        new(138, 143.5f, RadioFace.Receiver, "无线电 · 灰港调度", "灰港收到。货场已经腾空，可以进站。")
    ];
    private static readonly Cue[] Notices = [
        new(0, 8, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "发射台挨打了！先把冲进院子的敌军清掉，抓紧抢修设备！", "发射台遇袭，清敌抢修！"),
        new(0, 8, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "发射台快撑不住了！能动的部队全都拉回来，死保发射台！", "发射台危急，全力回防！"),
        new(0, 8, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "公频全靠这座发射台撑着！各站马上就要核对完了，死保发射台！", "核对未完，死保发射台！"),
        new(0, 8, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "一座旧巨炮被打毁了！先别管炮位，赶紧补上防线缺口，保住发射台！", "旧巨炮损毁，补防缺口。"),
        new(0, 8, RadioFace.Xu, "无线电 · 许岑 / 作战参谋", "三座巨炮全没了！别在外面缠斗了，赶紧撤回院口保住发射台！", "巨炮全毁，退守院口！")
    ];
    private const string FirstVolleyStatus = "旧巨炮开火，补防两院口。";
    private static readonly Cue[] Accounts = [
        Withdrawal[10] with { Face = RadioFace.Lu, SpeakerName = "无线电 · 陆峥 / 北线驻防军", Words = "这份排车表北线签字。可盆地被炸毁的营地，司令部得照单补足油料和车辆！" },
        Withdrawal[10] with { Face = RadioFace.Gu, SpeakerName = "无线电 · 顾岚 / 白石矿务警卫队", Words = "这份表白石签字。盆地被砸坏的矿区设备，司令部得照单包赔，一分不能少！" },
        Withdrawal[10] with { Face = RadioFace.Liang, SpeakerName = "无线电 · 梁绍 / 铁轨运输卫队", Words = "车我照这张表来排。不过许岑，盆地被炸毁的站场，司令部得照单赔清楚！" },
        Withdrawal[10] with { Face = RadioFace.Fang, SpeakerName = "无线电 · 方苓 / 南岸地方防卫队", Words = "南岸签字。不过盆地的伤亡和损毁，司令部得照册抚恤，沿线的路也一并包修！" },
        Withdrawal[10] with { Face = RadioFace.Wei, SpeakerName = "无线电 · 魏廷 / 边境独立旅", Words = "独立旅签字。盆地折了我半座营地，司令部照单把人和车补齐，不许拖延。" }
    ];
    private static readonly Cue Receipt = Withdrawal[11] with { Words = "战损已经核定了，司令部照单赔付，沿线也会一并抢修。协议落定了！" };

    // The saved surrender flags distinguish a lost camp from an empty road.
    // Radio operators are off the map and can still read their own registers.
    private bool Defeated(int side) => world.HasSurrendered(side);
    private bool AnyCampDown => Defeated(1) || Defeated(2) || Defeated(3) || Defeated(4) || Defeated(5);
    private bool Hit(int side) => (Report & (1 << side)) != 0;
    private Cue CampReply(Cue c)
    {
        if (!AnyCampDown && !(c.From == 1670 && (absent & (1<<3)) != 0)) return c;
        bool noStrike = State.StrikeResolved && State.StrikeSite < 0;
        string words = c.From switch
        {
            360 when Defeated(1) => Hit(1) ? "盆地砸完我营地，山脚又把北线人马端了！现在还想开机搅黄刚批的油和车皮，这笔账没完！" : "山脚营地被你们端了，我认栽！可你们一路伪造调度令、强抢道口，北线刚批下来的油和车皮，别想靠开机搅黄了！",
            408 when Defeated(2) => Hit(2) ? "少挑拨！盆地砸完我营地，山脚又拆了白石前线！贺副司令保了矿列和备件，别家还在围山，你们今天别想顺当开机！" : "少在这儿挑拨！山脚营地虽被你们拆了，可贺副司令保了矿列直发灰港和备件，我们井下等不起，白石绝不认你们开机！",
            434 when Defeated(1) => "外头车皮够不够用，等别家砸了你们那座破发射台，我们自己算账，少在这儿挑拨！",
            580 when Defeated(4) => Hit(4) ? "盆地刚挨过重火力，山脚营地又让你们端了！通报说开机还要征运粮车，南岸绝不会信你们！" : "山脚营地是被你们打垮了，可贺峻通报说你们一开机就要发全线征车令！各镇眼看断粮，运粮车绝不能被收走！",
            760 when Defeated(5) => Hit(5) ? "盆地折了半座营地，山脚又被你们端了，两笔账都记着呢。贺峻答应给长驻地，我不会替你们说话。" : "少跟我扯什么底档。山脚营地我认赔，可贺峻答应给块长驻地，能领给养也能修车，这条件我不会松口。",
            936 when Defeated(3) => noStrike ? "山顶三座巨炮是全打哑了，可我山脚营地早折进去了！再这么耗下去，剩下几家也扛不住。" : "我山脚营地都打没了，贺峻居然连重型导弹车都拉来了？刚才那一发炸下来，整条盘山路都在抖！",
            960 when Defeated(4) && noStrike => "炮位是拔干净了，可山顶还在硬扛！各镇带去的队伍已经折在山脚了，再打下去还图什么！",
            984 when Defeated(1) => noStrike ? "少啰嗦！我北线营地虽没了，可三座巨炮全哑了，他们院口挡不住，剩下的几家趁现在压上去！" : "少婆婆妈妈的！我北线营地虽折了，可山顶巨炮刚拔掉一座，防线松了，剩下的几家趁现在压上去！",
            1224 when AnyCampDown => "别管山脚折了哪家营地！全线停运一天谁都亏不起，油料和车皮照旧，还站着的部队给我压上去！",
            1424 when Defeated(2) => "都少吵吵！山脚我白石的队伍是打没了，可道口先翻值班簿核对，自己人没出声前，矿区绝不松口！",
            1500 when AnyCampDown => "五份底档和断线指令全都发齐了！山下剩下的敌军想赶在各站回话前砸毁发射台，顶住这一阵！",
            1524 when Defeated(3) => "折返道岔那边收齐了。我山脚的队伍虽早被打散了，等道口接进公频出了声，我第一个认账。",
            1544 when Defeated(1) => "要认你自己认！我山脚虽折了兵，北坡道口没开口前，北线绝不放行！",
            1544 when Defeated(3) => "要认你自己认！北坡道口没开口，北线照打！",
            1560 when world.HighlandBreakthrough => "五个道口的值班台全都接进来了！山下再没炮火搅局，谁开口说话，司令部和五家都能听得清清楚楚！",
            1640 when Defeated(3) => Hit(3) ? "值班簿对上了，043确实不假。盆地那发导弹和山脚这笔账我另算，外站不再派人，先听南堤怎么报！" : "值班簿对上了，043确实不假。我山脚那点人马已经被你们打散了，外站也不再派人添乱，先听南堤怎么报！",
            1670 when Defeated(3) || (absent & (1<<3)) != 0 => "连老梁那边都认了043是真的？南堤值班房，快把那晚的值班簿翻出来，一字别漏！",
            1750 when Defeated(4) => Hit(4) ? "043刚锁道岔，044就往里押车——高地没撒谎！盆地和山脚的账我记着，可不替假话填命，南岸不再派兵！" : "043刚把道岔锁死，三分钟后044偏要把补给车往里押！山脚带去的队员白白折进去了，这糊弄谁呢，南岸各镇不再发一兵一卒！",
            1780 when Defeated(1) && Defeated(2) && Defeated(5) => "那俩道口早被先遣队通了气！独立旅、白石、北线别被唬住，外线道口给我卡死了，答应你们的油料、车皮和驻地照算！",
            1780 when Defeated(1) || Defeated(2) || Defeated(5) => "那俩道口早被先遣队通了气！山脚还站着的部队别停，压上去！答应各家的油料、车皮和驻地照算！",
            1860 when Defeated(5) => Hit(5) ? "21:18还在九点半前头，贺峻靠不住，长驻地也悬了。盆地和山脚的账先挂着，独立旅不再往这边派兵。" : "21:18还在九点半前头。贺峻这套话圆不上了，山脚营地白赔进去，长驻地看样子也悬了。独立旅不会再往这儿添兵。",
            1890 when Defeated(1) && Defeated(2) => "前头三家全都核对认账了！白石、北线，山脚的队伍都打没了，三份记录也全对上了，你们还要替贺峻兜底吗？",
            1890 when Defeated(3) || Defeated(4) || Defeated(5) => "前头三家全都核对认账、退出战局了！白石、北线，三份记录全对上了，你们还要替贺峻硬撑吗？",
            1980 when Defeated(2) => Hit(2) ? "陆峥，听见没，21:09原通行单有效！盆地和山脚的账另算，白石不再出人——你去问北坡041怎么写的！" : "陆峥，听清没有？21:09的042写着原通行单有效！矿区派去山脚的人马白陪着打光了，白石不再出人——你问问北坡，041到底怎么写的！",
            2006 when Defeated(1) => "陆峥，别查041了！快叫北坡把台关了，别替他们作证，北线的油和车皮我马上给你放行！",
            2132 when Defeated(1) => Hit(1) ? "拿我北线当枪使，害我盆地和山脚两头折兵！那笔账另算，传令外线各卡全部停手，不再替贺峻卖命！" : "拿我北线当枪使，从灰港一路耍到雾脊山脚，害我白白折了整座营地！传令外线各卡全部停手，谁也不许再给贺峻卖命！",
            _ => null
        };
        if (words == null) return c;
        string status = c.From switch
        {
            1500 => "底档发齐，余敌猛扑。",
            1560 => "五处道口接入公频。",
            1640 => "铁轨卫队确认043。",
            1750 => "南岸确认044。",
            1860 => "独立旅确认045。",
            1980 => "白石确认042。",
            2132 => "北线确认041，外线停手。",
            _ => null
        };
        return new Cue(c.From,c.Until,c.Face,c.SpeakerName,words,status);
    }

    // A cleared hillside has no further live waves to wait for. Play the
    // unanswered calls as a prelude on the same skippable closing timeline.
    // Cache derived cues outside the checkpoint's field schema.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<HighlandSequence,Cue[]> Debriefs = new();
    private Cue[] BreakthroughCalls => Debriefs.GetValue(this, s => s.BuildBreakthroughCalls());
    private Cue[] BuildBreakthroughCalls()
    {
        var calls = new System.Collections.Generic.List<Cue>();
        bool early = State.Seconds < HighlandOperation.PublicChannel;
        if (early)
        {
            calls.Add(new(0.5f,8.0f,RadioFace.Xu,Battle[1].SpeakerName,"山下五家营地全打瘫了，围山部队也清干净了！没了干扰，咱们立刻把底档和公频接通！","五家营地瘫痪，提前贯通联播。"));
            calls.Add(new(8.5f,15.5f,RadioFace.He,Battle[20].SpeakerName,"你们竟敢带兵下山把五家营地全拆了！高地发的都是假底档，各站别听他们胡扯！",null));
            calls.Add(new(16.5f,23.5f,RadioFace.Xu,Battle[1].SpeakerName,"没了拦阻，五份底档和断线指令都提前发齐了。各站正在接入公频，真假当众对账！","底档提前发齐，接入五站公频。"));
        }
        else calls.Add(new(0,8,RadioFace.Xu,Battle[1].SpeakerName,"山下最后一座敌营也打瘫了！发射台没了威胁，大家稳住，等剩下的道口核对完！","敌营全数击溃，安心完成核对。"));
        float cursor = early ? 24 : 8.5f;
        foreach (var original in Battle)
        {
            if (original.From < HighlandOperation.PublicChannel || original.Until <= State.Seconds) continue;
            var reply = CampReply(original);
            float hold = Math.Max(4.5f,reply.Words.Length / 4.5f);
            calls.Add(reply with { From = cursor, Until = cursor+hold });
            cursor += hold+.75f;
        }
        return calls.Select(c => c with { From=c.From-cursor, Until=c.Until-cursor }).ToArray();
    }

    private static readonly string[] CampAccounts = [
        "排车表五家都认，南岸签字。不过山脚打坏的营地和沿线道口，司令部得一并赔修！",
        "排车表北线签字。可盆地和山脚两处打毁的营地，司令部得照单补足油料和车辆！",
        "排车表白石签字。盆地矿区和山脚营地的损毁，司令部得照单包赔，一分不能少！",
        "车我照表排。不过许岑，盆地站场和山脚营地的损失，司令部得照单赔清楚！",
        "南岸签字。不过盆地和山脚的伤亡损毁，司令部得照册抚恤，沿线的路也一并包修！",
        "独立旅签字。盆地和山脚两处折掉的营地，司令部照单把人和车补齐，不许拖延。",
        "这份表五家都签。不过盆地和山脚打毁的营地战损，司令部必须照单全赔！",
    ];
    private Cue ClosingReply(Cue c)
    {
        bool cleared = world.HighlandBreakthrough;
        if (c == Withdrawal[0] && AnyCampDown)
            return c with { Words = cleared ? "山下彻底静了，五家前线全清光了。公频别关，把这笔账当面算清。" : "炮停了，余下的部队都在往山下退。公频别关，把这笔账当面算清。" };
        if (c == Withdrawal[1] && Defeated(1)) return c with { Words = "山脚营地白折了！拿041和042把我们当猴耍，贺峻，你出来说话！" };
        if (cleared)
        {
            if (c == Withdrawal[8]) return c with { Words = "先遣队下山击溃五家前线营地后，依然公开了全部底档。当晚司令部复令传遍沿线，外站扣留的车皮和存油陆续解封。" };
            if (c == Withdrawal[9]) return c with { Words = "前线营地虽在山脚折损，协议里各家兵权和排车仍照旧独立，粮食、矿石和油料按表轮运，独立旅也能进站补给修车。" };
            if (c == Withdrawal[11]) return c with { Words = Report == 0 ? "司令部认这笔账，山脚战损和沿线道口一并赔修。这份协议，落定了！" : "两处战损都核定了，司令部照单赔付，沿线也会一并抢修。协议落定了！" };
            if (c == Withdrawal[10] && Report == 0) return c with { Words = CampAccounts[0] };
        }
        if (Report != 0 && c == Withdrawal[11]) return Receipt;
        if (Report != 0 && c == Withdrawal[10])
        {
            int side = System.Numerics.BitOperations.TrailingZeroCount((uint)Report);
            var first = Accounts[side-1];
            bool single = (Report & (Report-1)) == 0;
            if (cleared) return first with { Words = CampAccounts[single ? side : 6] };
            return single ? first : first with { Words = "这份表五家都签。不过盆地挨炸那几家营地的战损，司令部必须照单全赔！" };
        }
        return c;
    }

    private int notice = -1, absent;
    private string previousStatus;
    private float noticeUntil;
    private int Report => world.BasinStrikeReport & 62;
    private float Clock => Striking || Opening || Departing || Complete ? elapsed : State.Seconds;
    private Cue Current
    {
        get
        {
            float t = Clock;
            if (world.Won && world.HighlandBreakthrough && !Departing && !Complete) return null;
            if (Departing && elapsed < 0)
                return BreakthroughCalls.FirstOrDefault(call => t >= call.From && t < call.Until);
            var list = Striking ? Missile : Opening ? Arrival : Departing || Complete ? Withdrawal : Battle;
            foreach (var c in list)
            {
                if (t < c.From || t >= c.Until) continue;
                if (Departing || Complete) return ClosingReply(c);
                return list == Battle ? CampReply(c) : c;
            }
            // Old checkpoints can contain a pending alert, including the former
            // first-volley voice at index 5. Never mask a scheduled transmission.
            return !Striking && !Opening && !Departing && !Complete && t < noticeUntil && (uint)notice < Notices.Length
                ? Notices[notice] : null;
        }
    }
    private string Line(Cue cue)
    {
        if (cue == null) return "";
        if (cue.NoStrike != null && State.StrikeResolved && State.StrikeSite < 0) return cue.NoStrike;
        bool hit = (Report & (1 << cue.Side)) != 0;
        if (cue.Empty != null && (absent & (1 << cue.Side)) != 0)
            return hit ? cue.StrikeEmpty : cue.Empty;
        return hit ? cue.Strike : cue.Words;
    }
    internal bool Narrating => Departing && Current?.SpeakerName == "旁白";
    internal float NarrationOpacity => Narrating ? Math.Min(Smooth((Clock-Current.From)/.5f),
        Smooth((Current.Until-Clock)/.55f)) : 0;
    internal override string RadioSpeaker => Current?.SpeakerName ?? Speaker;
    internal override RadioFace Voice => Current?.Face ?? RadioFace.Xu;
    internal override string Caption => Line(Current);
    internal override string FieldRadio => Caption;
    internal override float CaptionSecondsLeft
    {
        get
        {
            var cue = Current;
            if (cue == null) return 0;
            return (cue.From == 0 ? noticeUntil : cue.Until) - Clock;
        }
    }
    internal override string[] Debrief => world.HighlandBreakthrough
        ? ["先遣队下山击溃五家前线营地，仍当众公开底档；五处道口核实坐实贺峻诬陷揽权，司令部将其免职收押并放还扣留的车皮和存油。",
            Report == 0 ? "五家保留原有独立权并签下长期复通协议，山脚营地与沿线损毁由司令部赔修；头一班货运经石门转运，重新驶入灰港。" : "五家保留原有独立权并签下长期复通协议，盆地与雾脊山脚战损由司令部照单赔付；头一班货运经石门转运驶入灰港。"]
        : ["五处道口与底档坐实了贺峻的诬陷和揽权，司令部撤销他的全部指令并将他免职收押，外站扣留的车皮和存油全部放还。",
        Report == 0 ? "五家保留原有独立权并签下长期复通协议，沿线损毁由司令部包修；头一班货运经石门转运，重新驶入灰港。" : "五家保留原有独立权并签下长期复通协议，盆地重击的战损由司令部照单赔付；头一班货运经石门转运驶入灰港。"];
    internal override string Failure => !State.Tower.Alive ?
        State.Seconds < HighlandOperation.TransmissionComplete ? "应急发射台被毁，原始底档没能发齐给沿岸各站。" : "公开核对还没完成，应急发射台被毁，各站没能当面对清记录。" :
        world.Lost ? "先遣队失去全部作战单位与基地，雾脊高地失守。" : "雾脊高地未能守住，沿岸应急联播中断。";

    internal void BattleRadio()
    {
        var h = State;
        float t = h.Seconds;
        // Snapshot at the start of each reply, so a vehicle leaving mid-sentence
        // never changes the text under the player's eyes.
        foreach (var line in Battle)
            if (line.Empty != null && t >= line.From && t < line.From + 1f/60 && !h.Active(line.Side))
                absent |= 1 << line.Side;
        float hp = h.Tower.Hp / (float)h.Tower.T.Hp;
        int guns = h.Guns.Count(g => g.Alive);
        // Do not replay an old voiced tip after loading a pre-revision save.
        if (notice >= Notices.Length) { notice = -1; noticeUntil = 0; }
        if (t >= noticeUntil)
        {
            int Try(int index) => (h.Warned & (1 << index)) == 0 ? index : -1;
            int next = hp < .35f ? Try(t < HighlandOperation.PublicChannel ? 1 : 2) : hp < .7f ? Try(0) : -1;
            if (next < 0 && guns < 3) next = Try(guns == 0 ? 4 : 3);
            if (next >= 0 && !Battle.Any(c => c.From < t + Notices[next].Until && c.Until > t))
            {
                notice = next;
                noticeUntil = t + Notices[next].Until;
                h.Warned |= 1 << next;
                if (hp < .35f) h.Warned |= 1;
                if (guns == 0) h.Warned |= 8;
            }
        }
        var cue = Current;
        string status = cue?.Status;
        // Publish the two results when the clerk has finished reading each record.
        if (t >= Battle[^3].From && t < Battle[^1].From)
            status = t >= HighlandOperation.SignaturesChecked ? Battle[^2].Status :
                t >= HighlandOperation.LastReport ? Battle[^3].Status : null;
        const int firstVolley = 1 << 5;
        if (status == null && t >= noticeUntil && t < 1020 && h.FirstVolleys != 0 && (h.Warned & firstVolley) == 0)
        {
            h.Warned |= firstVolley;
            status = FirstVolleyStatus;
        }
        if (status != null && status != previousStatus) world.Radio = status;
        previousStatus = status;
    }
}

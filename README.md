# 《赤锈问剑》（Sword Master Duel / SMD）

东方废土铸炉武侠 × **`270×480` 竖屏 Hi-bit 像素** 1v1 轻肉鸽剑斗游戏。

> **当前分支：`feat/smd-m1-vertical-slice`（里程碑 `M1-P2-Pass`）**  
> 本分支交付第 1 关「**焦煤关**」完整可玩的竖屏垂直切片（含局外据点「歇炭栈」、6 步节点路线、攻守物理惯性打击条、内力「心火」× 蒸汽机械「炉压」双道自由混修、悬赏强敌、熄炉营地、关底 Boss「炉首 · 庞三」、统一母带融合 CC0 音效与 SIL OFL 1.1 清晰像素字体）。原 `main` 分支保持冻结不变。

---

## 实机预览

<table>
  <tr>
    <td align="center"><b>歇炭栈 · 局外据点</b></td>
    <td align="center"><b>焦煤关 · 三流派刀光与双道提示</b></td>
    <td align="center"><b>熄炉营地 · 程序化活火星与休整</b></td>
  </tr>
  <tr>
    <td><img src=".github/media/hub_xietanzhan.png" width="260" alt="歇炭栈局外据点" /></td>
    <td><img src=".github/media/battle_slashes_dualpath.png" width="260" alt="三流派刀光与心火过旺横幅" /></td>
    <td><img src=".github/media/campfire_embers.png" width="260" alt="熄炉营地与程序化活火星" /></td>
  </tr>
</table>

---

## 核心玩法与 M1 切片亮点

- **敌方全明牌意图 × 物理惯性攻守打击条**
  - 敌方头顶实时明牌展示攻击/架防/蓄力/必杀意图；
  - `0~100` 物理刹车滑块（负重决定刹车惯性、精神影响滑块速度）；常规进攻从容目押，主动架招/闪反或面对 Boss 蓄力必杀时弹出 `1.5s` 短窗防守截招条，并可消耗 **剑心洞察** 触发慢放底牌。
- **双道自由混修（心火 × 炉压）**
  - **内力道「心火」**：高爆发、刀锋炽燃，过旺时风险与收益并存；
  - **蒸汽机械道「炉压」**：稳刹车、厚甲修补与破壳重击；装配气阀或蒸汽/混修招式时主角自动叠套可拆卸气阀护臂差分；
  - 支持「以气烧汽」「炽汽共鸣」跨道联动，不锁死单一构筑路线。
- **完整 6 步闯关与局外双通货循环**
  - **歇炭栈（局外据点）**：黑炭交予周铁头（日常外出时由阿炭代班）解锁机械蓝图与淬炼，净水交予姜婆永久提升体魄与内力底蕴；
  - **焦煤关 6 步路线**：序战小兵 → 废土奇遇/小兵 → 进阶恶战 → 悬赏强敌/断剑行商（笑语） → 熄炉营地（牢煤） → 关底 Boss「炉首 · 庞三」；
  - **通用结算卡与长按详情**：战败与凯旋均配有独立深炭底结算卡（含战绩、黑炭/净水留存账单与本局构筑），战斗与奖励界面支持长按查看招式/装备/状态详情。
- **视听与可读性规格**
  - `270×480` 逻辑分辨率（`4×` 整数缩放至 `1080×1920`），`PPU=16` 最近邻点采样无滤波；
  - 全工程采用 SIL OFL 1.1 开源像素字体（整数倍字号 + HintedSmooth + PixelPerfect）；
  - 全部 `15` 枚活跃战斗/UI/营地音效经统一石窟早反射母带融合，短促音效采用无损 PCM 加载，奇遇/行商/营地自动平滑压低背景配乐突出炉火环境循环。

---

## 本地运行指南（Quick Start）

- **推荐引擎**：**`Unity 2022.3.62f3`**（Built-in Render Pipeline，Linear Color Space）
- **运行步骤**：
  1. 克隆本分支：
     ```bash
     git clone -b feat/smd-m1-vertical-slice https://github.com/zxy199193/Sword-Master-Duel.git
     ```
  2. 打开 Unity Hub → **Add project from disk**，选择仓库根目录。
  3. 打开主场景：`Assets/Scenes/STG01_VerticalSlice.unity`。
  4. 将 **Game 视图** 分辨率切换为竖屏 **`1080×1920`**（9:16）。
  5. 点击 **Play** 即可从歇炭栈出发完整体验第 1 关「焦煤关」垂直切片。

---

## 工程目录说明

```text
├── .github/media/             # README 实机展示截图（独立于 Unity Assets）
├── Assets/
│   ├── Scripts/               # 核心战斗状态机、物理打击条、局内外循环、UI 与音频控制器
│   ├── Resource/              # 像素角色/场景/VFX、SIL OFL 1.1 字体与 CC0 音效资产
│   ├── Data/M1/               # 第 1 关结构化配置资产（ScriptableObject）
│   ├── Prefab/SMD_V2/         # 舞台、UI 面板与战斗特效预制体
│   └── Scenes/                # 主场景 STG01_VerticalSlice.unity（及历史基线场景）
├── Packages/                  # 标准 Unity 官方包依赖清单
└── ProjectSettings/           # Unity 2022.3.62f3 工程设置
```

---

## 开源字体与音频许可（Open Licenses）

- **字体（SIL OFL 1.1，可自由商用）**
  - [`Fusion Pixel 12px / 10px Proportional (zh_hans)`](https://github.com/TakWolf/fusion-pixel-font)
  - [`Source Han Serif CN Bold`](https://github.com/adobe-fonts/source-han-serif)
  - 完整许可与版权说明文本随附于 `Assets/Resource/Fonts/`。
- **战斗 / UI / 营地音效（`Assets/Resource/Audio/P2C/`）**
  - 均基于 **CC0 1.0 Universal** 公共领域素材与原创程序合成制作，商用安全、免强制署名。
- **背景音乐（BGM）**
  - 当前 `Assets/Resource/Audio/*.mp3` 为开发期临时占位配乐，正式分幕原创 BGM 将于后续里程碑替换。

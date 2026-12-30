<p align="center"><img src="images/banner.jpg" alt="VARGSUND" width="100%"></p>

<p align="center">
<a href="report/VARGSUND_%E9%96%8B%E7%99%BA%E5%AE%8C%E4%BA%86%E5%A0%B1%E5%91%8A%E6%9B%B8_%E7%AC%AC3.0%E7%89%88.pdf"><b>報告書を読む（PDF、64ページ）</b></a>　｜　<a href="#プレイ動画"><b>プレイ動画</b></a>　｜　<a href="#報告書の内容"><b>報告書の内容</b></a>　｜　<a href="#ソースコード"><b>ソースコード</b></a>
</p>

VARGSUND は、寒い海辺の半島を舞台にした、一人プレイのゾンビサバイバルゲームです。現在の AI を使って、3Dのオープンワールドゲームをどこまで作れるのかを確かめるために、2026年12月30日から31日にかけて試作しました。

銃やアイテムのモデル、効果音、UI は、1日で納得のいく質まで作ることができました。一方で、ゲームとしての面白さは作り込むことができず、最終的に開発の中止を決めました。このリポジトリでは、その過程で得られた成果と課題をまとめた報告書、プレイ動画、ソースコードを公開しています。

> 閲覧用に公開しています。内容の二次利用は許可していません（[利用条件](LICENSE.md)）。

## どんなゲームか

プレイヤーは架空の半島に漂着し、食料や水、薬、武器を探しながら、感染者や病気から身を守ります。明確なクリアはなく、できるだけ長く生き延びることを目指します。

| ![漁村での移動](images/play_walk.gif) | ![煙の上がる現場へ向かう](images/play_smoke.gif) |
|:---:|:---:|
| 漁村や森林など、9か所を探索する | 遠くに上がる煙を目印に、銃を探しに行く |
| ![猟銃のリロード](images/play_reload.gif) | ![時刻と天候の変化](images/play_day.gif) |
| 5丁の銃は、それぞれ違う動きでリロードする | 時刻と天候によって、光と音が変わる |

| 探索画面 | 体の状態 | 地図 |
|:---:|:---:|:---:|
| ![探索画面](images/ui_hud1.jpg) | ![体の状態](images/ui_body2.jpg) | ![地図](images/ui_map.jpg) |
| 表示を最小限に抑えた | 病名は出さず、症状から推測する | 現在地は出さず、方位磁石で割り出す |

| 項目 | 内容 |
|---|---|
| ジャンル | オープンワールド・サバイバル（一人プレイ） |
| 対応機種 | iPhone、iPad（タッチ操作、コントローラー） |
| ゲームエンジン | Unity 6000.3.25f1（URP） |
| 使用した AI | Claude Opus 5.6（Claude Code）、Codex（GPT-6.3 Astra ほか）、ElevenLabs |
| 規模 | 約1km四方のマップ、建物24棟、アイテム68種類、効果音868個、16画面 |
| 自動テスト | 240件すべて合格 |

## 報告書の内容

報告書の要点を紹介します。詳しくは [VARGSUND 開発完了報告書 第3.0版（PDF、64ページ）](report/VARGSUND_%E9%96%8B%E7%99%BA%E5%AE%8C%E4%BA%86%E5%A0%B1%E5%91%8A%E6%9B%B8_%E7%AC%AC3.0%E7%89%88.pdf) をご覧ください。

### 開発を通して分かったこと

- **モデリング**：最初に Claude が作成したモデルは安っぽい見た目でしたが、Codex にテクスチャの制作や銃の作り直しを任せたことで、品質が大きく向上しました。
- **効果音**：AI が苦手とする分野ですが、ElevenLabs による生成と実銃の録音を組み合わせることで、十分に補うことができました。
- **面白さ**：着想を得た DayZ の本質は、他のプレイヤーと助け合うのか、敵対するのかという駆け引きにあります。一人プレイではそれを再現できず、代わりになる要素も用意できませんでした。
- **次回に向けて**：最初に Git を準備し、簡単なモックアップで面白さを確かめてから、本格的な制作に移るようにしたいと考えています。

### 銃：初期案から最終版へ

| 初期案 | 最終版 |
|:---:|:---:|
| ![.45口径拳銃の初期案](images/g0_pistol_45.jpg) | ![.45口径拳銃の最終版](images/g1_pistol_45.jpg) |
| 文章の説明だけで作成したモデル | 参考写真と寸法をもとに、輪郭のズレを測りながら作り直したモデル |

### アイテム：無地のモデルから完成まで

| 1. 無地のモデル | 2. 質感の設定 | 3. ラベルの貼り付け | 4. 汚れや傷の追加 |
|:---:|:---:|:---:|:---:|
| ![無地のモデル](images/can_bean_can_1_clay.jpg) | ![質感の設定](images/can_bean_can_2_metal.jpg) | ![ラベルの貼り付け](images/can_bean_can_4_label.jpg) | ![汚れや傷の追加](images/can_bean_can_5_final.jpg) |

モデルは、Claude Code が Python のコードを書いて Blender を動かし、作成しています。3Dソフトを手作業で操作する工程はありません。

### 報告書の一部

| [![エグゼクティブサマリー](images/page_4.jpg)](report/VARGSUND_%E9%96%8B%E7%99%BA%E5%AE%8C%E4%BA%86%E5%A0%B1%E5%91%8A%E6%9B%B8_%E7%AC%AC3.0%E7%89%88.pdf) | [![Codex によるテクスチャの改善](images/page_11.jpg)](report/VARGSUND_%E9%96%8B%E7%99%BA%E5%AE%8C%E4%BA%86%E5%A0%B1%E5%91%8A%E6%9B%B8_%E7%AC%AC3.0%E7%89%88.pdf) |
|:---:|:---:|
| エグゼクティブサマリー（4ページ） | Codex によるテクスチャの改善（11ページ） |
| [![アイテムの一覧](images/page_31.jpg)](report/VARGSUND_%E9%96%8B%E7%99%BA%E5%AE%8C%E4%BA%86%E5%A0%B1%E5%91%8A%E6%9B%B8_%E7%AC%AC3.0%E7%89%88.pdf) | [![Blender の操作方法](images/page_47.jpg)](report/VARGSUND_%E9%96%8B%E7%99%BA%E5%AE%8C%E4%BA%86%E5%A0%B1%E5%91%8A%E6%9B%B8_%E7%AC%AC3.0%E7%89%88.pdf) |
| 実装したアイテムの一覧（31ページ） | Claude Code が Blender を動かす方法（47ページ） |

| 章 | 主な内容 | ページ |
|---|---|---|
| 1. 概要 | 成果と中止の理由、目標に対する達成度、開発スケジュール | 3〜7 |
| 2. 振り返り | 良かった点と課題、その原因 | 8〜16 |
| 3. 制作物 | マップ、キャラクター、銃、アイテム、UI、サウンド | 17〜42 |
| 4. 技術構成 | アーキテクチャ、制作工程、Blender の操作方法 | 43〜48 |
| 5. 開発コスト | 作業時間、トークン数、従量課金だった場合の費用の概算 | 49〜53 |
| 6. 今後に向けて | 次回の進め方、AI の得意分野、今後のモーション制作 | 54〜59 |
| 付録 | 動画の一覧、既知の不具合、ライセンス | 60〜64 |

**[報告書の全文を読む（PDF、64ページ）](report/VARGSUND_%E9%96%8B%E7%99%BA%E5%AE%8C%E4%BA%86%E5%A0%B1%E5%91%8A%E6%9B%B8_%E7%AC%AC3.0%E7%89%88.pdf)**

## プレイ動画

自動プレイの仕組みを使い、1フレームずつ描画して撮影しました。音声もゲーム内で再生されたものです。実機でのフレームレートを示すものではありません。

GitHub の画面では動画を再生できないため、リンクを押すとファイルがダウンロードされます。

| 動画 | 内容 | 長さ |
|---|---|---|
| [01_walk.mp4](https://github.com/Tomopu/vargsund/raw/main/movies/01_walk.mp4) | 漁村での移動 | 17秒 |
| [02_guns.mp4](https://github.com/Tomopu/vargsund/raw/main/movies/02_guns.mp4) | 5丁の銃の射撃とリロード | 38秒 |
| [03_reload.mp4](https://github.com/Tomopu/vargsund/raw/main/movies/03_reload.mp4) | リロードの手元 | 21秒 |
| [04_infected.mp4](https://github.com/Tomopu/vargsund/raw/main/movies/04_infected.mp4) | 感染者との戦闘 | 12秒 |
| [05_smoke.mp4](https://github.com/Tomopu/vargsund/raw/main/movies/05_smoke.mp4) | 煙の上がるイベント | 20秒 |
| [06_day.mp4](https://github.com/Tomopu/vargsund/raw/main/movies/06_day.mp4) | 時刻と天候の変化 | 22秒 |
| [07_screens.mp4](https://github.com/Tomopu/vargsund/raw/main/movies/07_screens.mp4) | UI の操作 | 24秒 |

## ソースコード

ゲームのルールを Unity の描画処理から切り離し、ゲームを起動しなくてもテストやシミュレーションを行えるようにしています。

```mermaid
flowchart TD
    App["App：各機能の統合、敵の出現、サウンド、照準"] --> Game["Game：移動、感染者の挙動、入力、セーブ"]
    App --> World["World：天候、草木の描画、扉、鳥、焚き火"]
    App --> Characters["Characters：モデルの切り替え、銃の構え、敵の動き"]
    UI["UI：各画面と共通部品"] --> App
    Game --> Core["Core：体調、病気、アイテム、敵の思考（Unity に依存しない）"]
    App --> Core
    UI --> Core
```

```text
.
├── report/    開発完了報告書（PDF）
├── movies/    プレイ動画（7本）
├── images/    README で使用している画像
└── code/
    ├── Assets/_Project/
    │   ├── Scripts/    ゲーム本体（C#）
    │   ├── Art/        キャラクターの表示と手の動きのコード
    │   ├── Tests/      自動テスト、動画の撮影
    │   └── Editor/     マップの生成と検査、ビルド
    └── Tools/          Blender によるモデル生成、画像や音の加工（Python など）
```

音声、3Dモデル、画像、シーンは含まれていないため、このリポジトリだけでゲームを動かすことはできません。音声ファイルは、ElevenLabs の規約で単体での配布が禁止されているため公開していません。

## 使用した素材

ゲームと動画では、次の素材を使用しています。詳しいライセンスは報告書の「使用した素材とライセンス」に記載しました。

- キャラクターと一部のアニメーション：[Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox)（MIT License、Copyright (c) Microsoft Corporation）
- 家具、岩、地面など：[Poly Haven](https://polyhaven.com/)（CC0）
- 鳥の3Dモデル（いずれも [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)、形や色を変更して使用）
  - [Crow](https://sketchfab.com/3d-models/crow-45a169ef98804f06a9b7a4af1a04d6f9)（zixisun02）
  - [seagull v1](https://sketchfab.com/3d-models/seagull-v1-f3fa166ff6bd4ffe8133f6f6eed74d64)（Julian Johnson-Mortimer）
  - [Seagull](https://sketchfab.com/3d-models/seagull-dd79fddb754f47caa3145e7d184e3e58)（Bwinji Shamutete）
- 銃声の録音：[The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library)（CC0）
- その他の効果音：ElevenLabs で生成
- 銃のモデル、ラベル、一部のアニメーション：Codex（OpenAI）で生成

## 参考にした動画とサイト

- **[AI生成した架空のゲーム映像を本物のゲームに実装してみる【Higgsfield】](https://www.youtube.com/watch?v=FhBgrg6v9bU)**（YouTube チャンネル：[だるまと赤べこ](https://www.youtube.com/@darmasama)）
  動画生成 AI で作った映像から動きを取り出し、実際のゲームに組み込むまでを紹介している動画です。うまくいかなかった部分も含めて過程が丁寧に説明されており、大変勉強になりました。AI を使ったゲーム開発に興味のある方には、ぜひ元の動画をご覧いただきたいです。報告書の「今後のモーション制作」で画面を2枚引用しています。
- **[WA／コルトM1911A1ミリタリーCB](https://riksguns.com/guns1911/wa_m1911a1cb.html)**（[RIKSGUNS](https://riksguns.com/)）
  .45口径拳銃のモデルを作る際に、形の参考にしたエアガンのレビューページです。報告書の「Blender の操作方法（2）」の比較図で写真を引用しています。

引用している写真と動画の画面の著作権は、それぞれの制作者に帰属します。掲載に問題がある場合は、Issue でお知らせいただければ速やかに対応します。

## 利用条件

このリポジトリは閲覧用に公開しています。コード、文書、画像、動画の無断での複製、改変、再配布、他の作品への組み込みはご遠慮ください。詳しくは [LICENSE.md](LICENSE.md) をご覧ください。

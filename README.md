# AI生成画像メタデータ台帳 (無料版)

AI生成画像(PNG / JPEG / WebP)から、プロンプト・ネガティブプロンプト・シード・
モデル・サンプラー等のメタデータを読み取って一覧・検索できるWindowsツールです。
元画像は読み取るだけで、変更は一切しません。

## 対応メタデータ

- Stable Diffusion WebUI(A1111)形式: PNGの `parameters` テキストチャンク
- ComfyUI形式: PNGの `prompt` / `workflow` JSON
- NovelAI形式: PNGの `Comment` JSON + `Description` / `Source`
- EXIF(UserComment / ImageDescription / XPComment)・XMP(dc:description等)
- PNGは tEXt / zTXt / iTXt / eXIf チャンク、JPEGは APP1、WebPは EXIF/XMP チャンクを自前解析

## 無料版でできること

- フォルダ(サブフォルダ含む)・ファイルの読み取りと一覧表示
- キーワード検索(プロンプト・モデル・シード等を横断)
- 詳細表示(プロンプト全文・生メタデータ)

有料版では、台帳保存(JSON)・モデル/シード等の条件検索・CSV書き出し・
重複/類似プロンプト検出が使えます。

## 動作環境

- Windows 10/11 (64bit)
- .NET 10 Desktop Runtime (x64)

## ビルド

```
dotnet build AiImageMetadataLedger.vbproj -c Release
```

自動検証: `AiImageMetadataLedger.exe --selftest selftest-output`
(ダミーPNGにメタデータを埋めて読み取りを検証します)

インストーラー: `Installer/build.ps1` で publish 後、Inno Setup で
`Installer/AiImageMetadataLedger.iss` をコンパイルしてください。

## ライセンス

GPL-3.0。外部ライブラリは使用していません(THIRD_PARTY_NOTICES.md参照)。

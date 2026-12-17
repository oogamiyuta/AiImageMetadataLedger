# Third Party Notices

本ソフトウェアは外部ライブラリを使用していません。

- PNGチャンク(tEXt/zTXt/iTXt/eXIf)・JPEG(APP1)・WebP(EXIF/XMP)・EXIF(TIFF)の解析はすべて自前実装です。
- JSON解析は .NET 標準の System.Text.Json、圧縮展開は System.IO.Compression を使用しています(.NET ランタイムの一部、MITライセンス)。
- インストーラーの作成には Inno Setup を使用しています(ビルド時のみ。配布物に Inno Setup 本体は含まれません)。

商用販売に影響するライセンス(AGPL等)の依存はありません。

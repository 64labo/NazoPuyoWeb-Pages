# 謎ぷよ Studio

[ブラウザで開く](https://64labo.github.io/NazoPuyoWeb-Pages/)

GitHub Pages向けの独立した Blazor WebAssembly (.NET 10) アプリ。サーバー、データベース、保存機能は不要です。盤面・ツモ・条件編集、手動プレイ、戻る／進む、外部問題URLの取込、共有URLでの問題復元に対応します。

## 対応範囲

- IPS pn.html: 色ペア・おじゃま・待ち、壁・鉄・固、検証済み17クリア条件
- IPS Fever pfn.html: 2〜4枠ぷよ・でかぷよ、おじゃま・待ち、全消し・連鎖数・同時色数
- ぷよパーク: 縦・横3個ぷよ、4連結、壁・鉄を除く全消し
- Pon!通 1.2 studio: 通常／だいかいてん／クロスかいてん／水中、色ペアと対応規則の固定回転、単独連鎖数条件

未対応条件は読み替えず拒否します。手動プレイヤーであり全解探索・唯一性証明は含みません。共有URLは問題データだけをフラグメントに格納し、どこかに保存する仕組みではありません。

## 開発

.NET 10 の修正済み SDK 10.0.405 以降 (runtime 10.0.16) を推奨します。

```sh
dotnet run --project src/NazoPuyoWeb.Pages
dotnet publish src/NazoPuyoWeb.Pages -c Release
```

UI、URL解読、共有・履歴管理はBlazor/C#。同梱の検証済み WASM バイナリが盤面遷移・条件判定を行います。プレイヤーのビルドでは別のRustツールチェーンは不要です。ルール本体のソースはこのリポジトリの対象外です。

静的公開用アセットは `docs/` に配置しています。公開用の `wwwroot` を `docs/` へ反映し、`.nojekyll` と相対ベースパスを維持してください。ローカルでビルド・確認後、Pages の公開元を main / docs とします。独自の自動ビルドCIは設定していません。

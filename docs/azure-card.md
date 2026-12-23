# 謎ぷよ Studio の画像付き共有URL

通常の GitHub Pages の共有URL（`#p=v2....`）はそのまま維持する。本番 Azure
Functions のベースURLを設定すると、共有URL作成時に「X向け画像付きURL」が
別に表示される。「Xに投稿」は画像付きURLをセットした投稿作成画面を開くだけで、自動投稿はしない。従来URLを作るだけでは Azure Functions にアクセスしない。

## 仕組み

- `GET /p/v2.<data>` は HTTP 200 で OGP と X Card のメタデータを含む HTML。
  ページを取得するクローラにリダイレクト応答を返さない。
- `GET /i/v2.<data>.png` は問題盤面・条件・操作列を描いた 1200×600 の PNG。
  13段目、通常/水中、特殊ぷよ、×、組ぷよ形状、固定操作を表示する。サイト名を省き、SNS側のタイトル表示と重ならないよう下端100pxを空ける。4個消しの連結数表示は省略する。条件の文言は編集・プレイ画面と共通で、色指定不要の条件から対象色を省く。
  長い操作列は最初の16手と残り件数を表示し、全操作はプレイ画面で確認できる。
- ブラウザは HTML の静的 JavaScript で現在の Pages のプレイ画面へ移動。
  JavaScript 非対応の場合も、同じプレイURLへのリンクがある。
- データは既存の v2 を共有し、URLのCRC・デコード後の検証・最大256操作の
  上限を維持する。問題データのDB、Solver、外部画像取得、APIキーは不要。
- PNG と HTML に HTTP キャッシュヘッダー、ETag、GET/HEADを用意。
  同じETagの条件付き要求は PNGを再描画しない。キャッシュがヒットせず
  Functionsまで到達した要求は実行数として課金対象になる場合がある。
  Xのキャッシュ期間や実際のカード表示はX側の動作に依存する。

画像は本プロジェクトの公開済み PuyoShape の曲線と Noto Sans CJK JP の
固定文字画像を使う。機能実行時にフォントやネイティブ画像ライブラリを
インストールしない。フォントのライセンスは CardCore/Assets/NOTO-LICENSE.txt。
画像の意味を変える場合は CardService の RendererVersion を更新する。

## ローカル

.NET 10 SDK、Azure Functions Core Tools v4。必要なら Azurite を利用する。
local.settings.example.json を local.settings.json としてコピー（Gitへ入れない）。

```sh
dotnet restore src/NazoPuyoWeb.CardFunctions
dotnet build src/NazoPuyoWeb.CardFunctions -c Release
dotnet run --project tests/NazoPuyoWeb.CardTests -c Release -- tests/NazoPuyoWeb.Pages.ContractTests/reference.json card-images
cd src/NazoPuyoWeb.CardFunctions
func start
```

ブラウザなしでも試せる代替のローカル dev host が tests/NazoPuyoWeb.CardDevHost。
本物の Functions のHTTP入口は Core Tools で試す。HTMLとPNGが取れる例：

```sh
curl -i http://localhost:7071/p/v2.AAUEAwGhIQQgEgQgBAJABEABQAEAAaP1
curl -o preview.png http://localhost:7071/i/v2.AAUEAwGhIQQgEgQgBAJABEABQAEAAaP1.png
```

## Azureへ配置する場合（費用を伴う別工程）

[Microsoft Learn: Flex Consumption](https://learn.microsoft.com/azure/azure-functions/flex-consumption-how-to)
と [料金](https://azure.microsoft.com/pricing/details/functions/) を確認する。Linux の
.NET 10 isolated では Flex Consumption を使用できる。無料試用版では Flex を
選択できない場合があるため、Windows 従量課金の .NET 10 isolated を利用できる。
常時起動なし、低い最大インスタンス数、専用 Standard_LRS ストレージを使う。ストレージはランタイムとデプロイパッケージ用で、問題DBではない。
無料枠はサブスクリプションで共有され、ストレージ、転送、監視ログは別料金になり得る。
予算アラートは強制停止ではない。公開HTTPには第三者からのアクセスがあるため、
本番で実行数・転送量と請求額を監視し、必要ならリソースを停止する。

1. Azure CLI の `az account show` で承認済みのサブスクリプションを確認。
   `az functionapp list-flexconsumption-locations` と
   `az functionapp list-flexconsumption-runtimes --location REGION --runtime dotnet-isolated`
   でリージョンと10.0の対応を確認する。Windows 従量課金では
   `az functionapp list-runtimes --os windows` を使用する。
2. 承認された専用リソースグループ・ストレージ・Function Appを用意して
   HTTPS限定、常時起動0、低い最大インスタンス数、必要最小限のログを構成する。
   既存アプリへ上書きデプロイしない。ストレージのコンテナを公開しない。
3. App Settingsの `CARD_PUBLIC_BASE_URL` を実際のHTTPSルート（末尾 /）、
   `CARD_PLAY_BASE_URL` を `https://64labo.github.io/NazoPuyoWeb-Pages/` に設定。
   Function Appの既定ホスト名はAzureの出力から取得し、推測しない。
4. `dotnet publish src/NazoPuyoWeb.CardFunctions -c Release -o publish-card` の
   出力内容（host.jsonがZIPの直下）からZIPを作り、承認された専用アプリだけに
   `az functionapp deployment source config-zip --resource-group RG --name APP --src card.zip --build-remote false`
   で配置する。
5. 公開HTTPSで200 HTML、PNG、ETag/304、HEADと不正URLの404を検証。
   外部ブラウザで直接プレイを確認する。
6. `src/NazoPuyoWeb.Pages/wwwroot/card-config.json` の publicBaseUrl を
   実ベースURLに設定し、Pagesを更新する。未設定時は通常共有のみ。
   Xの実際のカード表示は投稿またはXのプレビューから別途確認する。
   勝手にXへ投稿しない。

設定を公開するとカードURLは公開の任意パズルリンクになる。プログラムは
同一のHTTPSベースからのみOGP URLを組み立て、問題による外部通信・任意リダイレクト、
ユーザー指定フォントなどを行わない。一般的な匿名公開HTTPサービスとして
アクセス急増・不正利用の費用リスクは残る。

## 今回の公開構成

- 本番カード入口: `https://nazopuyo-card-64labo.azurewebsites.net/`
- 東日本、Windows 従量課金、.NET 10 isolated、最大1インスタンス。
- 専用 Standard_LRS 1個。ホストストレージは専用のユーザー割当マネージドID
  （Storage Blob Data Owner、対象ストレージのみ）。Windows 従量課金の
  Azure Files の接続情報は Azure の保護されたアプリ設定で管理する。
- HTTPS限定、FTP・SCM基本認証無効、Entra認証でZIPを配置。
- Application Insights と継続的デプロイは無効。無料試用版の制限は維持する。

# Microsoft Store 提出手順（MSIX）

本書は `TimeKeeper`（Microsoft Store 表示名: `Time_Keeper`）を MSIX パッケージ（`.msixupload`）として Microsoft Store に公開する手順をまとめたものです。

> **識別情報の既定値:** Publisher / PublisherDisplayName は開発者アカウント値（AstroFrame と同一）である `CN=6FF133DD-3322-4764-A9BC-3AC5510DAB0D` / `Tatsuki` を既定値として設定済みです。Identity Name の既定値は `Tatsuki.TimeKeeper` です。Partner Center で予約したアプリの製品 ID 画面に表示される値と異なる場合は、ワークフロー入力または環境変数で上書きしてください。

## 1. Partner Center での準備と名前予約

1. [Microsoft Partner Center](https://partner.microsoft.com/dashboard) にサインインします。
2. **アプリとゲーム** → **新しい製品** → **MSIX または PWA アプリ** を選択します。
3. アプリ名を予約します（本アプリは `Time_Keeper` として予約済み。「タイムキーパー」は予約できなかった）。マニフェストの `Package/Properties/DisplayName` は予約名と完全一致させること。
4. 作成したアプリの詳細画面を開き、**製品管理** → **製品 ID**（Product identity）を確認します。

## 2. 識別情報 3 値の取得

**製品 ID** 画面から以下の 3 つの値を控えます。

| Partner Center の項目 | 本リポジトリでの変数 / ワークフロー入力 | `AppxManifest.xml` 差し替え先 |
|---|---|---|
| `Package/Identity/Name` | `store_identity_name`（環境変数 `MSIX_IDENTITY_NAME`） | `{{IDENTITY_NAME}}` |
| `Package/Identity/Publisher` | `store_identity_publisher`（環境変数 `MSIX_IDENTITY_PUBLISHER`） | `{{IDENTITY_PUBLISHER}}` |
| `Package/Properties/PublisherDisplayName` | `store_publisher_display_name`（環境変数 `MSIX_PUBLISHER_DISPLAY_NAME`） | `{{PUBLISHER_DISPLAY_NAME}}` |

※ 値は大文字・小文字や `CN=` の書式を含めて Partner Center の表示と完全に一致させてください。

## 3. Store 提出用 `.msixupload` のビルド

### 方法 A: GitHub Actions（推奨）

1. GitHub リポジトリの **Actions** → **Build and Release TimeKeeper** を開きます。
2. **Run workflow** をクリックし、以下を入力します。
   - `version`: 公開版数（例: `1.0.0`。MSIX では自動で `1.0.0.0` に正規化されます）
   - `create_release`: GitHub Release を同時作成する場合は `true`
   - `store_identity_name`: 既定値 `Tatsuki.TimeKeeper`（製品 ID 画面の値と異なる場合のみ変更）
   - `store_identity_publisher`: 既定値 `CN=6FF133DD-3322-4764-A9BC-3AC5510DAB0D`
   - `store_publisher_display_name`: 既定値 `Tatsuki`
3. 完了後、成果物から以下の Store 提出用ファイルを取得します。
   - `03-TimeKeeper-<version>-windows.msixupload`

### 方法 B: Windows 上でのローカルビルド

```powershell
# 既定値（Tatsuki.TimeKeeper / CN=6FF133DD-3322-4764-A9BC-3AC5510DAB0D / Tatsuki）でよい場合は設定不要
$env:MSIX_IDENTITY_NAME = "Tatsuki.TimeKeeper"
$env:MSIX_IDENTITY_PUBLISHER = "CN=6FF133DD-3322-4764-A9BC-3AC5510DAB0D"
$env:MSIX_PUBLISHER_DISPLAY_NAME = "Tatsuki"

dotnet publish src/TimeKeeper/TimeKeeper.csproj -c Release -r win-x64 --self-contained true -o dist/win-x64
./packaging/windows/build-msix.ps1 `
  -PublishDir dist/win-x64 `
  -OutputDir dist/msix `
  -Architecture x64 `
  -Version 1.0.0
```

### テスト用自己署名について

Store へ提出するパッケージは提出後に Microsoft 側で再署名されます。一方、ローカル配布・検証用の `.msix` に署名したい場合は、CI シークレットに以下を登録できます（証明書ファイルは絶対にリポジトリへコミットしないでください）。

- `MSIX_CERT_BASE64`: PFX 証明書を Base64 エンコードした文字列
- `MSIX_CERT_PASSWORD`: PFX のパスワード

シークレット未設定の場合、スクリプトは警告を出したうえで未署名の `.msix` と `.msixupload` を生成します。

## 4. Partner Center へのアップロードと提出

1. Partner Center で新しい申請（Submission）を作成します。
2. **パッケージ** 画面で `03-TimeKeeper-<version>-windows.msixupload`（x64 / arm64 両方を含むバンドル入り）をアップロードします。
3. **プロパティ** でカテゴリ（例: 生産性 / ユーティリティとツール）と `runFullTrust`（デスクトップ ブリッジ / フル トラスト アプリ）の利用理由を簡潔に記載します。
   - 例: 「学術会議向けデスクトップタイマーとして、チャイム音声の再生および計測中の画面スリープ抑止を行うためフル トラスト実行が必要です。」
4. **ストア登録情報**（日本語）にアプリ名・説明文・スクリーンショットを登録します。
5. **年齢区分** の質問票に回答します。
6. **審査のために送信** をクリックします。

## 5. プライバシー申告内容（データ収集なし）

本アプリは以下の仕様のため、**ユーザーデータの収集・外部送信は一切行いません。**

- インターネット通信を行わない。
- 個人情報・診断データ・利用状況テレメトリを収集しない。
- アカウント作成・ログイン・広告 SDK・解析 SDK を含まない。
- 保存されるデータは利用者が入力した設定値（初期時刻、ベル時刻、メッセージ、テーマ）のみで、端末内の `ApplicationData/TimeKeeper/settings.json` にローカル保存される。

Partner Center のプライバシー関連質問票では「データ収集なし（個人情報を収集・送信しない）」として申告し、プライバシーポリシー URL が求められた場合は上記内容を記載した公開ページ（例: GitHub リポジトリ上のドキュメント URL）を指定してください。

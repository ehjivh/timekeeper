# タイムキーパー (TimeKeeper)

学術会議向けタイマー「Time Keeper」（原作者: Ichiro Maruta、MIT ライセンス）の Windows / macOS 用ネイティブアプリです。チャイム通知、外観（ダーク/ライト/システムに合わせる）切替、フェーズ配色テーマ、カウントアップ/カウントダウン、テンプレート管理、2画面モードを備えています。

- アプリ名: `TimeKeeper`
- 最新リリース: `v0.2.1`（Windows / macOS ネイティブ版。配布物は GitHub Releases から取得できます）
- Microsoft Store: `Time_Keeper` として公開中です（v0.2.1）
- 対象 OS: Windows 10/11（x64 / arm64）、macOS 12 以降（Apple Silicon arm64 / Intel x64）
- 技術構成: .NET 11（`net11.0`）、Avalonia 12.2.2（単一 UI / コードビハインド実装）

## 機能

- **状態管理**: 待機（`STANDBY`）/ 開始（状態表示は空）/ 一時停止（`PAUSED`）
- **計測モード（カウントアップ / カウントダウン）**:
  - **カウントアップ（既定）**: 初期時刻から増加します。ベル1〜3は経過時間のしきい値として鳴ります。
  - **カウントダウン**: 初期時刻（開始時の残り時間）から減少し、0 を過ぎると負の値（超過表示）で継続します。ベル1〜3は残り時間のしきい値として鳴ります（例: 初期 `3:00`、ベル1 `1:00` は残り1分で鳴動）。
  - モード切替は設定画面から行います。ツールバーの時刻入力欄横に現在のモード（`UP` / `DOWN`）を表示します。
- **時刻入力**: 初期時刻（既定 `0:00`）、ベル1（`15:00`）、ベル2（`20:00`）、ベル3（`25:00`）。入力は `[-]分:秒` のみ（分は59を超えてよい。例: `90:00`）。入力欄は白背景・黒文字です。
- **時刻表示**: 負の時間は切り上げ表示（例: `-0.5` 秒は `−00:01`、0 到達で `00:00`）、1時間以上は `H:MM:SS`、マイナス記号は `−`（U+2212）を使用します。
- **ベル通知**: 開始中にベル時刻を通過した瞬間にチャイム1/2/3を再生し、フェーズを 1/2/3 に進めます。一時停止・再開を挟んでも二重に鳴りません。時刻の強制設定で飛び越えたベルは鳴りません。
- **メッセージ**: 1行の編集可能メッセージ（既定: `クリックしてメッセージを編集`）。時刻の下に太字・中央揃えで表示します。
- **外観（ダーク / ライト / システムに合わせる）**:
  - フェーズ配色テーマとは独立した設定です。既定は `ダーク`。
  - `ライト` では上部ツールバーが明るい灰色になり、`標準` テーマの表示領域は白背景・黒文字になります。
  - `システムに合わせる` では OS の外観設定に追従し、OS 側で切り替えた場合も即時反映されます。
- **フェーズ配色テーマ（3種）**:
  - `標準`: 外観に従う（ダークは黒背景・白文字、ライトは白背景・黒文字）
  - `例`: フェーズ2で黄文字、フェーズ3で赤背景（フェーズ色は外観より優先）
  - `信号機`: フェーズ0 `ForestGreen` / フェーズ1 `DarkOrange` / フェーズ2 `FireBrick` / フェーズ3 赤（フェーズ色は外観より優先）
- **テンプレート**:
  - 初期時刻・ベル1〜3・モード・メッセージをまとめた設定をツールバーのコンボボックスから1操作で適用できます。適用時は待機状態に戻ります。
  - 組み込みテンプレート（削除不可）:
    - `既定`: 初期 `0:00` / ベル `15:00`, `20:00`, `25:00` / カウントアップ
    - `通常発表15分`: 初期 `0:00` / ベル `12:00`, `14:00`, `15:00` / カウントアップ
    - `ポスター発表3分`: 初期 `3:00` / ベル（残り）`1:00`, `0:30`, `0:00` / カウントダウン
  - ユーザーテンプレートは設定画面から現在の設定を名前付きで保存・削除できます。
- **2画面モード**:
  - **制御ウィンドウ**: 操作・時刻入力・テンプレート選択・メッセージ編集を行います。閉じるとアプリを終了します。
  - **表示ウィンドウ**: 時刻・状態・メッセージのみを大きく表示し、操作部品は置きません。`F11` / `Esc` / ダブルクリックで全画面表示を切り替えられます。閉じると単画面に戻り（アプリは終了しない）、2画面設定も OFF に更新されます。
  - タイマーエンジンは1つだけ共有され、操作・強制時刻設定・メッセージ編集・テーマ・外観変更が即時反映されます。
  - 2画面 ON の状態は設定に保存され、次回起動時に表示ウィンドウを自動で開きます。
- **設定画面**:
  - 「設定」ボタンから開きます。変更は即時反映され自動保存されます（OK / キャンセル方式ではありません）。
  - 項目: 外観（ダーク/ライト/システムに合わせる）、フェーズ配色テーマ（標準/例/信号機）、計測モード（カウントアップ/カウントダウン）、2画面モード ON/OFF、音声チェック（チャイム1再生）、テンプレート管理（保存・削除）。
- **時刻の強制設定**: 制御ウィンドウの時刻表示をダブルクリックすると設定ダイアログが開きます。
- **設定の自動保存**: 時刻設定・メッセージ・外観・テーマ・モード・2画面状態・選択中テンプレート・ユーザーテンプレートを `ApplicationData/TimeKeeper/settings.json` に自動保存し、起動時に復元します。旧形式の設定ファイル（新項目なし）も既定値で補完し、破損した設定ファイルは既定値で起動します。
- **全画面表示とスリープ抑止**: 制御ウィンドウはボタン / `F11` で切替、`Esc` で解除できます。開始中は画面スリープを抑止します（Windows: `SetThreadExecutionState`、macOS: `caffeinate`）。

## 使い方

上部ツールバーは最小構成です: リセット / 開始 / 一時停止、初期時刻・ベル1〜3、モード表示（`UP` / `DOWN`）、テンプレート選択、設定、全画面。ボタン文字は中央揃えです。

1. テンプレートを選ぶか、上部ツールバーで初期時刻・ベル1〜3を入力します。
2. 必要に応じて「設定」ボタンから外観・テーマ・計測モード・2画面モード・音声チェック・テンプレート管理を行います。
3. 「開始」または `Space` キーで計測を始めます。「一時停止」で停止、「リセット」で初期時刻・フェーズ0に戻ります。
4. 計測中に制御ウィンドウの時刻表示をダブルクリックすると、任意の時刻へ変更できます。

### キーボード操作

| キー | 動作 |
|---|---|
| `Space` | 開始 / 一時停止の切替（制御ウィンドウのみ。待機中は開始、入力欄フォーカス中は無効） |
| `F11` | 全画面表示の切替（制御ウィンドウ / 表示ウィンドウ） |
| `Esc` | 全画面表示の解除（制御ウィンドウ / 表示ウィンドウ） |

### 設定ファイルの保存先

- Windows: `%APPDATA%\TimeKeeper\settings.json`
- macOS: `~/Library/Application Support/TimeKeeper/settings.json`

### 音声エラーログ

- Windows: `%TEMP%\TimeKeeper\audio.log`
- macOS: `$TMPDIR/TimeKeeper/audio.log`

## 対象外の機能（OBS 連携）

**OBS Studio との連携機能（シーン名 `:standby` / `:reset` / `:start` / `:pause` 連動）は、ネイティブ版では対象外です。** OBS のブラウザソースからタイマーを制御したい場合は、`web/` の Web 版をご利用ください。

## Web 版（`web/`）との関係

リポジトリ内の `web/` には原作者の HTML 版 Time Keeper を保持し、ネイティブ版の改良も取り込んでいます。Web 版の主な機能は次のとおりです。

- Reset / Start / Pause、ボタン文字の中央揃え、入力欄の白背景・黒文字と分:秒入力
- 外観 Dark / Light / System（OS の `prefers-color-scheme` に追従）
- カウントアップ / カウントダウンモード、テンプレート（組み込み3種＋ユーザーテンプレートを `localStorage` に保存）
- 設定モーダル（外観・フェーズ配色テーマ・モード・2画面・音声チェック・テンプレート管理）
- 2画面モード（`display.html` の表示専用ウィンドウと BroadcastChannel / postMessage で同期）
- PWA 対応: Service Worker がアプリ一式をキャッシュし、初回オンライン訪問後はオフラインでも起動・計測できます。ブラウザの「インストール」または「ホーム画面に追加」でアプリとして追加できます（HTTPS 配信時のみ有効で、`file://` では働きません）
- URL ハッシュによる設定保存（`t0`〜`t3`、`m`、`th` に加え、外観 `ap` とモード `mode`）と、OBS ブラウザソース連携（`:standby` / `:reset` / `:start` / `:pause`）

ネイティブ版ではチャイム音源を複製せず、`web/wav/chime1.wav`〜`chime3.wav` をビルド時のリンク（`AvaloniaResource`）で埋め込んでいます。GitHub Pages では `web/` を公開し、ルートの `index.html` は旧 URL から `web/` へ転送します。Web 版の詳細は [web/README.md](web/README.md) を参照してください。

## ビルド・テスト方法

必要環境: .NET 11 SDK（自己完結 publish 対応）、Python 3 + Pillow（アイコン生成時）。

```bash
# コア自己テスト（外部テストフレームワーク不使用）
dotnet run --project tests/TimeKeeper.SelfTest/TimeKeeper.SelfTest.csproj -c Release

# Windows 自己完結 publish（例: x64）
dotnet publish src/TimeKeeper/TimeKeeper.csproj -c Release -r win-x64 --self-contained true -o dist/win-x64

# macOS 自己完結 publish（例: Apple Silicon）
dotnet publish src/TimeKeeper/TimeKeeper.csproj -c Release -r osx-arm64 --self-contained true -o dist/osx-arm64
```

### アイコン生成とパッケージ化

アイコンはバイナリをリポジトリに含めず、`tools/generate_icons.py` で生成します。

```bash
pip install pillow
python3 tools/generate_icons.py --target windows --output dist/icons-win
python3 tools/generate_icons.py --target macos --output dist/icons-mac
```

- Windows MSIX / `.msixupload`: `packaging/windows/build-msix.ps1` を使用します。Store 提出手順は [docs/STORE-SUBMISSION.md](docs/STORE-SUBMISSION.md) を参照してください。
- macOS `.app` / `.dmg`: `packaging/macos/build-dmg.sh` を使用します。

## リリース方法

版数は `Directory.Build.props` の `<Version>`（既定 `1.0.0`）で一元管理します。GitHub Actions の手動ワークフロー **「Build and Release TimeKeeper」**（`.github/workflows/release.yml`）を実行してください。

1. Actions タブで **Build and Release TimeKeeper** を選びます。
2. 必要に応じて `version`（3部 `X.Y.Z` または 4部 `X.Y.Z.W`）と `create_release` を指定します。
3. Microsoft Store 用の識別情報は既定値として設定済みです（Identity Name `Tatsuki.TimeKeeper`、Publisher `CN=6FF133DD-3322-4764-A9BC-3AC5510DAB0D`、PublisherDisplayName `Tatsuki`）。Partner Center の製品 ID 画面の値と異なる場合は `store_identity_name` 等の入力で上書きしてください。
4. ワークフローは以下を生成します。
   - `01-TimeKeeper-<version>-windows-x64.zip`
   - `02-TimeKeeper-<version>-windows-arm64.zip`
   - `03-TimeKeeper-<version>-windows.msixupload`
   - `04-TimeKeeper-<version>-macos-arm64.dmg`
   - `05-TimeKeeper-<version>-macos-x64.dmg`
   - `06-TimeKeeper-<version>-windows-sideload.cer`（MSIX手動インストール用証明書）
   - `99-SHA256SUMS.txt`

### インストール方法

- **Microsoft Store版（Windows）**: Microsoft Store で `Time_Keeper` を検索してインストールします。証明書の登録は不要です。
- **Windows ポータブル版**: `01`（x64）または `02`（arm64）の zip を展開し、`TimeKeeper.exe` を実行します。
- **Windows MSIX版**: 先に `06-...-sideload.cer` をダブルクリックし、「ローカルコンピューター」の「信頼されたルート証明機関」または「信頼されたユーザー」へインストールしてから、`03-...msixupload` 内の `.msixbundle` をダブルクリックしてインストールします。証明書はリリースごとにCIで生成される自己署名証明書のため、更新のたびに新しい証明書の登録が必要です。Microsoft Store経由の場合はこの手順は不要です。
- **macOS版**: `04`（Apple Silicon）または `05`（Intel）の DMG を開き、`TimeKeeper.app` を Applications へドラッグします。アドホック署名のみで公証されていないため、初回起動時に警告が出た場合は右クリック→「開く」を選択してください。

macOS 向け `.app` / `.dmg` は**コード署名および Apple 公証なし**でビルドされます。初回起動時に Gatekeeper の警告が表示される場合は、Finder で右クリックして「開く」を選択するか、システム設定の「プライバシーとセキュリティ」から許可してください。

同名タグ `v<version>` または GitHub Release が既に存在する場合、リリース作成ジョブは上書きせず失敗します。`docs/release-notes/v<version>.md` がある場合はその内容をリリースノートに使用し、なければ自動生成されます。

## ドキュメント

- [docs/SPEC.md](docs/SPEC.md) — 仕様要約、HTML 版との対応表、未検証項目
- [docs/STORE-SUBMISSION.md](docs/STORE-SUBMISSION.md) — Microsoft Store 提出手順
- [docs/store-update-v0.2.1.md](docs/store-update-v0.2.1.md) — Microsoft Store 更新用まとめ（v0.2.1 のリリースノート・登録情報）
- [docs/release-notes/v1.0.0.md](docs/release-notes/v1.0.0.md) — v1.0.0 リリースノート
- [web/README.md](web/README.md) — Web 版の説明

## ライセンスと原作者

本ソフトウェアは MIT ライセンスで公開されています。詳細は [LICENSE](LICENSE) を参照してください。

- 原作者: Copyright (c) 2014-2023 Ichiro Maruta

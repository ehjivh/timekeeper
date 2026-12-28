# TimeKeeper ネイティブ版 仕様書

## 1. 概要

学術会議向けタイマー「Time Keeper」（原作者: Ichiro Maruta、MIT）の Windows / macOS ネイティブアプリケーション仕様です。

- アプリ名: `TimeKeeper` / 表示名: `タイムキーパー`
- フレームワーク: .NET 11（`net11.0`）、Avalonia 12.2.2（`Avalonia` / `Avalonia.Desktop` / `Avalonia.Themes.Fluent`）
- 設計方針: コードビハインド実装、トリミング対応（`PublishTrimmed=true`, `TrimMode=full`）、ソース生成 JSON シリアライズ（`AppSettingsJsonContext`）、追加 NuGet 依存なし
- 版数管理: `Directory.Build.props` の `Version`（既定 `1.0.0`）。MSIX 用は 3部（`X.Y.Z`）を 4部（`X.Y.Z.0`）へ正規化（各要素 `0..65535`）。

## 2. プロジェクト構成

| パス | 役割 |
|---|---|
| `src/TimeKeeper.Core/TimerMode.cs` | 計測モード（`CountUp` / `CountDown`）列挙体と文字列変換・表示名 |
| `src/TimeKeeper.Core/TimerEngine.cs` | 単一のタイマー状態機械とベル通過判定（カウントアップ / カウントダウン両対応） |
| `src/TimeKeeper.Core/TimerState.cs` | `TimerState` / `BellEvent` / `TickResult` 定義 |
| `src/TimeKeeper.Core/TimerTemplate.cs` | テンプレート定義、組み込み3種、ユーザーテンプレートの検証・保存・削除 |
| `src/TimeKeeper.Core/ThemeDefinition.cs` | フェーズ配色テーマ（`Default` / `Example` / `Traffic`）および外観（`Dark` / `Light`） |
| `src/TimeKeeper.Core/TimeParser.cs` | 時刻入力解析（`[-]分:秒` のみ）と旧形式保存値の正規化 |
| `src/TimeKeeper.Core/TimeFormatter.cs` | 時刻表示整形（負値切り上げ、1時間以上 `H:MM:SS`、U+2212） |
| `src/TimeKeeper.Core/AppSettings.cs` | 設定モデル定義 |
| `src/TimeKeeper.Core/SettingsStore.cs` | ソース生成 JSON による設定の保存・復元・サニタイズ |
| `src/TimeKeeper.Core/DisplayLayoutCalculator.cs` | ウィンドウ寸法と文字数からのフォントサイズ計算 |
| `src/TimeKeeper.Core/VersionHelper.cs` | MSIX 4部版数への正規化・検証 |
| `src/TimeKeeper/MainWindow.axaml(.cs)` | 制御ウィンドウ（最小ツールバー、単一 `TimerEngine` の保持、各ウィンドウ同期） |
| `src/TimeKeeper/DisplayWindow.axaml(.cs)` | 表示ウィンドウ（時刻・状態・メッセージのみ、全画面切替対応） |
| `src/TimeKeeper/SettingsWindow.axaml(.cs)` | 設定ウィンドウ（即時反映・自動保存、OK/キャンセルなし） |
| `src/TimeKeeper/ForceTimeDialog.axaml(.cs)` | 時刻の強制設定モーダルダイアログ |
| `src/TimeKeeper/Services/ChimePlayer.cs` | 埋め込み WAV（`web/wav/chime1.wav`〜`chime3.wav`）の再生（Windows MCI waveaudio + `wait` / macOS `afplay`、失敗時は一時フォルダの `audio.log` へ記録） |
| `src/TimeKeeper/Services/SleepPreventer.cs` | 計測中のスリープ抑止（Windows `SetThreadExecutionState` / macOS `caffeinate`） |
| `tests/TimeKeeper.SelfTest/` | 外部テストフレームワークなしのコンソール自己テスト（失敗時非ゼロ終了） |
| `packaging/windows/` | MSIX 用 `AppxManifest.xml` テンプレートと `build-msix.ps1` |
| `packaging/macos/` | `Info.plist.template` と `.app` / `.dmg` 生成スクリプト `build-dmg.sh` |
| `tools/` | `generate_icons.py`（標準ライブラリ + Pillow のみ） |
| `.github/workflows/` | `release.yml`、`pages.yml`、`migrate-web.yml` |
| `web/` | 原作者の HTML 版（`web/README.md` のみ日本語化） |

## 3. 主要機能仕様

### 3.1 外観（ダーク / ライト / システムに合わせる）とフェーズ配色テーマ

- 外観（`AppearanceMode`: `Dark` / `Light`）はフェーズ配色テーマ（`ThemeId`: `Default` / `Example` / `Traffic`）とは独立した設定軸。
- 既定は `Dark`。`Application.Current.RequestedThemeVariant` を即時切り替え、上部ツールバーはダーク `#1E1E1E` / ライト `#E8E8E8` に切り替える。
- `Default`（標準）テーマは外観に従い、ダークは `#000000` 背景・`#FFFFFF` 文字・`#FFA500` 状態文字、ライトは `#FFFFFF` 背景・`#111111` 文字・`#D96B00` 状態文字となる。
- `Example`（例）・`Traffic`（信号機）テーマは外観よりフェーズ色を優先する。
- 時刻入力4欄は外観にかかわらず白背景（`#FFFFFF`）・黒文字（`#111111`）。

### 3.2 計測モード（カウントアップ / カウントダウン）

- `CountUp`: 基準時刻から経過時間を加算し、`prevTime < bell && bell <= newTime` でベル発火・フェーズ進行。
- `CountDown`: 初期時刻（開始時の残り時間）から減算し、0 通過後は負の値で継続する（超過表示）。ベルは残り時間しきい値として `newTime <= bell && bell < prevTime` で発火・フェーズ進行。
- 一時停止・再開時は `_referenceWallMs` / `_referenceTimeMs` / `_lastTickTimeMs` を現在時刻で再アンカーし、二重鳴動を防ぐ。
- 強制時刻設定時も再アンカーし、飛び越えたベルは鳴らさない。
- モード変更時は待機状態・フェーズ0へ戻る。

### 3.3 テンプレート

- 組み込みテンプレート（削除不可）:
  - `builtin:default`（`既定`）: `0:00`, ベル `15:00` / `20:00` / `25:00`, `countup`, `クリックしてメッセージを編集`
  - `builtin:standard-15m`（`通常発表15分`）: `0:00`, ベル `12:00` / `14:00` / `15:00`, `countup`, `通常発表（15分）`
  - `builtin:poster-3m`（`ポスター発表3分`）: `3:00`, ベル `1:00` / `0:30` / `0:00`, `countdown`, `ポスター発表（3分）`
- ユーザーテンプレートは設定画面から現在の入力時刻・モード・メッセージを名前付きで保存（同名上書き可）・削除できる。空名・組み込み名との衝突は拒否する。
- ツールバーのコンボボックスでテンプレートを選択すると、入力欄・モード・メッセージへ反映し待機状態に戻る。手動編集またはモード変更で選択状態は解除される。

### 3.4 2画面モード

- `DesktopLifetime.ShutdownMode` は `OnMainWindowClose`。制御ウィンドウ（`MainWindow`）を閉じるとアプリ終了、表示ウィンドウ（`DisplayWindow`）を閉じてもアプリは終了せず単画面へ戻る（`DualScreenEnabled` を `false` に更新・保存）。
- `TimerEngine` は `MainWindow` が1つだけ保持し、開始・一時停止・リセット・強制時刻設定・メッセージ編集・外観・テーマ変更のたびに `DisplayWindow` へ即時反映する。
- `DisplayWindow` には操作部品を置かず、時刻・状態・メッセージのみ大きく表示する。`F11` / `Esc` / ダブルクリックで全画面切替が可能。
- 2画面 ON の状態は設定 JSON に保存され、次回起動時に表示ウィンドウを自動で開く。

### 3.5 ツールバーと設定画面

- **ツールバー（最小構成）**: リセット / 開始 / 一時停止、初期時刻・ベル1〜3、モード表示（`UP` / `DOWN`）、テンプレート選択コンボボックス、設定ボタン、全画面ボタン。
- **設定画面（即時反映・自動保存）**: 外観、フェーズ配色テーマ、計測モード、2画面モード ON/OFF、音声チェック（チャイム1再生）、テンプレート管理（保存・削除）。

### 3.6 設定 JSON（`ApplicationData/TimeKeeper/settings.json`）

| 項目 | 型 | 既定値 | 備考 |
|---|---|---|---|
| `InitialTime` | `string` | `"0:00"` | 分:秒へ正規化 |
| `Bell1` / `Bell2` / `Bell3` | `string` | `"15:00"` / `"20:00"` / `"25:00"` | 分:秒へ正規化 |
| `Message` | `string` | `"クリックしてメッセージを編集"` | 空文字も保持 |
| `Theme` | `string` | `"default"` | `"default"` / `"example"` / `"traffic"` |
| `Appearance` | `string` | `"dark"` | `"dark"` / `"light"` |
| `TimerMode` | `string` | `"countup"` | `"countup"` / `"countdown"` |
| `DualScreenEnabled` | `bool` | `false` | `true` の場合は起動時に表示ウィンドウを自動で開く |
| `SelectedTemplateId` | `string?` | `null` | 存在しない ID は `null` に正規化 |
| `UserTemplates` | `TimerTemplate[]` | `[]` | 無効要素・空名・組み込み名衝突を除外、不正 ID は再採番 |

旧形式（新項目なし）の JSON は欠落項目を既定値で補完する。破損または読み込み不能な場合は既定値で起動する。

## 4. HTML 版との対応表

| 機能 | HTML 版（`web/`） | ネイティブ版（`src/`） |
|---|---|---|
| 状態表示 | `STANDBY` / 空 / `PAUSED` | 同じ（`TimerEngine.StatusText`） |
| リセットボタン | 初期時刻・フェーズ0へ戻す | 同じ（`TimerEngine.Standby()`） |
| 開始・一時停止 | 開始中は開始無効、待機中は一時停止無効 | 同じ（`UpdateButtonStates()`） |
| 時刻入力4つ | `time0`〜`time3`（既定 `0:00`, `15:00`, `20:00`, `25:00`） | `InitialTimeBox`, `Bell1Box`〜`Bell3Box`（既定値同じ） |
| 時刻解析 | `parse_time` | `TimeParser.TryParseMilliseconds`（`-`/`−`、`:`/`∶`、入力は分:秒のみ） |
| 時刻整形 | `format_time`（負値切り上げ、1時間以上 `H:MM:SS`、U+2212） | `TimeFormatter.FormatMilliseconds`（同じ規則） |
| ベル通過判定 | `last_time < bell && bell <= cur_time` | `TimerEngine.Tick`（カウントアップ / カウントダウン両対応、二重鳴動なし、飛び越し鳴動なし） |
| 音声再生 | `Audio("./wav/chime*.mp3")` | `ChimePlayer`（`web/wav/chime*.wav` をリンク埋め込み、Windows MCI waveaudio + `wait` / macOS `afplay`） |
| 音声チェック | `chime1.mp3` を再生 | 設定画面の「音声チェック」ボタン（チャイム1再生） |
| 時刻の強制設定 | `#time` ダブルクリックで `prompt` | `TimeHitArea` ダブルクリックで `ForceTimeDialog` |
| メッセージ | 既定 `"Click to edit this message."` | 既定 `"クリックしてメッセージを編集"`（太字・中央揃え・1行） |
| フェーズ配色テーマ | `theme/default.css`, `example.css`, `traffic.css` | `ThemeDefinition`（設定画面で選択、同配色） |
| 外観切替 | なし | ダーク / ライト / システムに合わせる（設定画面で選択、`Default` テーマとツールバーに適用） |
| カウントダウンモード | 負の初期時刻で対応 | 専用 `TimerMode.CountDown`（残り時間しきい値・0通過後超過表示） |
| テンプレート | なし | 組み込み3種 + ユーザー保存・削除（ツールバーで1操作適用） |
| 2画面モード | なし | 制御ウィンドウ + 表示ウィンドウ（単一 `TimerEngine` 共有） |
| 設定保存 | URL ハッシュ | `SettingsStore`（ソース生成 JSON、破損・旧形式対応） |
| 自動サイズ調整 | `resize_display()` | `DisplayLayoutCalculator`（両ウィンドウで使用） |
| 全画面表示 | ブラウザ機能 | 制御: ボタン / `F11` / `Esc`、表示: ダブルクリック / `F11` / `Esc` |
| スリープ抑止 | なし | `SleepPreventer`（Windows `SetThreadExecutionState` / macOS `caffeinate`） |
| キーボード | なし | `Space` で開始/一時停止（制御ウィンドウのみ、入力欄フォーカス中は無効） |
| OBS 連携 | `window.obsstudio` でシーン連動 | **対象外**（`web/` 版を利用） |

## 5. 未検証項目（実機・CI 環境での確認が必要）

ローカル環境には .NET SDK・Windows・macOS・実機オーディオデバイスが存在しないため、以下は未検証です。

1. **ビルドと自己テスト実行**: CI（GitHub Actions）上での `TimeKeeper.SelfTest`（新規追加6テスト含む全19テスト）および Windows / macOS の `dotnet publish`（フル トリミング + ソース生成 JSON 含む）。
2. **実機表示と操作**: Avalonia 12.2.2 でのダーク/ライト切替、設定ウィンドウのレイアウト、ツールバー折り返し、ライトモード時の文字コントラスト、日本語 IME 入力。
3. **2画面モードの実機挙動**: マルチモニタ環境での表示ウィンドウ配置、全画面表示（`F11` / `Esc` / ダブルクリック）、ウィンドウを閉じた際の単画面復帰と起動時自動表示。
4. **MSIX / DMG パッケージ**: インストール、起動、アンインストール、署名/公証まわりの実機確認。
5. **音声再生**: Windows（`mciSendStringW`）および macOS（`afplay`）でのチャイム1/2/3の鳴動、連続再生、ログ記録、一時ファイル削除。
6. **スリープ抑止**: 計測中の画面自動消灯抑止および停止・終了時の解除（Windows / macOS）。

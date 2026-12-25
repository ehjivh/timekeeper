# TimeKeeper ネイティブ版 仕様書

## 1. 概要

学術会議向けタイマー「Time Keeper」（原作者: Ichiro Maruta、MIT）の HTML 版（`web/`）と同等機能を持つ Windows / macOS ネイティブアプリケーション仕様の要約です。

- アプリ名: `TimeKeeper` / 表示名: `タイムキーパー`
- フレームワーク: .NET 11（`net11.0`）、Avalonia 12.2.2（`Avalonia` / `Avalonia.Desktop` / `Avalonia.Themes.Fluent`）
- 設計方針: 単一 UI、コードビハインド実装、追加 NuGet 依存なし
- 版数管理: `Directory.Build.props` の `Version`（既定 `1.0.0`）。MSIX 用は 3部（`X.Y.Z`）を 4部（`X.Y.Z.0`）へ正規化（各要素 `0..65535`）。

## 2. プロジェクト構成

| パス | 役割 |
|---|---|
| `src/TimeKeeper.Core/` | 依存なしのロジック（時刻解析・整形、状態機械、ベル判定、テーマ、設定永続化、レイアウト計算、版数正規化） |
| `src/TimeKeeper/` | Avalonia デスクトップアプリ（WinExe、自己完結 publish 前提、チャイム音声は `web/wav/*.mp3` をリンク埋め込み） |
| `tests/TimeKeeper.SelfTest/` | 外部テストフレームワークなしのコンソール自己テスト（失敗時非ゼロ終了） |
| `packaging/windows/` | MSIX 用 `AppxManifest.xml` テンプレートと `build-msix.ps1` |
| `packaging/macos/` | `Info.plist.template` と `.app` / `.dmg` 生成スクリプト `build-dmg.sh` |
| `tools/` | `generate_icons.py`（標準ライブラリ + Pillow のみ） |
| `.github/workflows/` | `release.yml`、`pages.yml`、`migrate-web.yml` |
| `web/` | 原作者の HTML 版（`web/README.md` のみ日本語化） |

## 3. HTML 版との対応表

| 機能 | HTML 版（`web/`） | ネイティブ版（`src/`） |
|---|---|---|
| 状態表示 | `STANDBY` / 空 / `PAUSED` | 同じ（`TimerEngine.StatusText`） |
| 待機ボタン | 初期時刻・フェーズ0へ戻す | 同じ（`TimerEngine.Standby()`） |
| 開始・一時停止 | 開始中は開始無効、待機中は一時停止無効 | 同じ（`UpdateButtonStates()`） |
| 時刻入力4つ | `time0`〜`time3`（既定 `0:00`, `15:00`, `20:00`, `25:00`） | `InitialTimeBox`, `Bell1Box`〜`Bell3Box`（既定値同じ） |
| 時刻解析 | `parse_time`（`-`/`−`、`:`/`∶`、秒/`MM:SS`/`H:MM:SS`） | `TimeParser.TryParseMilliseconds`（同じ規則） |
| 時刻整形 | `format_time`（負値切り上げ、1時間以上 `H:MM:SS`、U+2212） | `TimeFormatter.FormatMilliseconds`（同じ規則） |
| ベル通過判定 | `last_time < bell && bell <= cur_time` | `TimerEngine.Tick`（一時停止後の二重鳴動なし、強制設定の飛び越しは鳴らさない） |
| 音声再生 | `Audio("./wav/chime*.mp3")` | `ChimePlayer`（埋め込みリンクを一時ファイルへ書き出し、Windows `mciSendStringW` / macOS `afplay`） |
| 音声チェック | `chime1.mp3` を再生 | 同じ（`SoundCheckButton`） |
| 時刻の強制設定 | `#time` ダブルクリックで `prompt` | `TimeHitArea` ダブルクリックで日本語モーダル `ForceTimeDialog` |
| メッセージ | 既定 `"Click to edit this message."` | 既定 `"クリックしてメッセージを編集"`（太字・中央揃え・1行） |
| テーマ3種 | `theme/default.css`, `example.css`, `traffic.css` | `ThemeDefinition`（同配色。ツールバーの `ComboBox` で選択） |
| 設定保存 | URL ハッシュ | `SettingsStore`（`ApplicationData/TimeKeeper/settings.json`、破損時既定値） |
| 自動サイズ調整 | `resize_display()` | `DisplayLayoutCalculator`（ウィンドウ寸法と文字数で計算） |
| 全画面表示 | ブラウザ機能 | ボタン / `F11` で切替、`Esc` で解除 |
| スリープ抑止 | なし（README で手動設定を注意喚起） | `SleepPreventer`（Windows `SetThreadExecutionState` / macOS `caffeinate`） |
| キーボード | なし | `Space` で開始/一時停止（待機中は開始、入力欄フォーカス中は無効） |
| OBS 連携 | `window.obsstudio` でシーン連動 | **対象外**（`web/` 版を利用） |

## 4. 未検証項目（実機・CI 環境での確認が必要）

本実装環境には .NET SDK・Windows・macOS・実機オーディオデバイスが存在しないため、以下は未検証です。

1. **ビルドと自己テスト実行**: CI（GitHub Actions）上での `TimeKeeper.SelfTest` および Windows / macOS の `dotnet publish`。
2. **実機表示**: Avalonia 12.2.2 でのフォント描画、ツールバー折り返し、テーマ切替時の配色、レスポンシブ文字サイズ、日本語 IME 入力。
3. **MSIX パッケージ導入**: 生成された `.msix` の Windows へのインストール、スタートメニュー表示、アイコン、アンインストール、`.msixupload` の Partner Center 検証。
4. **DMG 起動**: 生成された `.dmg` のマウント、`/Applications` への配置、Apple Silicon / Intel それぞれの起動と Gatekeeper 挙動（未署名・未公証）。
5. **音声再生**: Windows（`mciSendStringW`）および macOS（`afplay`）でのチャイム1/2/3の鳴動、連続再生、一時ファイル削除。
6. **スリープ抑止**: 計測中の画面自動消灯抑止および停止・終了時の解除（Windows / macOS）。

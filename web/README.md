# Time Keeper（HTML 版）

学術会議向けの、通知チャイム付き HTML5 / JavaScript 製タイマーです。

### 使い方

https://maruta.github.io/timekeeper/  
にアクセスするか、このリポジトリのローカルコピーを開いて利用できます。

**:bangbang: スクリーンセーバーや画面の自動消灯をオフにするよう注意してください :bangbang:**

### 設定の保存方法

現在の設定はすべて URL に含まれます。ブックマークするだけで設定を保存できます。

Google Chrome でローカルコピーを開いている場合、セキュリティ上の理由で Chrome は URL の自動更新を許可しません。左上の Time Keeper ロゴが現在の設定を含む URL へのリンクになっているため、そこから URL を取得できます。

### カウントダウンタイマーとして使うには

[初期時刻とベル時刻に負の値を設定してください。](http://maruta.github.io/timekeeper/#t0=-15:00&t1=-10:00&t2=-5:00&t3=0:00&m=Click%20to%20edit%20this%20message.)

### 外観のカスタマイズ方法

* `timekeeper/theme/default.css` を編集します。
* `body` タグに付与されるクラスを使うことで、タイマーのフェーズや状態に応じて外観を変更できます。
* テーマは URL で指定できます。  
  http://maruta.github.io/timekeeper/#th=example  
  この場合、`default.css` の代わりに `timekeeper/theme/example.css` が読み込まれます。

### OBS Studio のブラウザソースで使う場合

* Time Keeper を OBS Studio のブラウザソースとして読み込むと、シーン切り替えとタイマー操作を連動させることができます。
* シーン名に `:standby`、`:start`、`:pause` というキーワードを含むシーンへ切り替えると、対応するボタンが押されたのと同じ動作になります。

https://user-images.githubusercontent.com/486675/118618497-a43d7780-b7fe-11eb-8662-587abeeae9ab.mp4

### ライセンス

Time Keeper は MIT ライセンスの下で公開されているオープンソースソフトウェアです。

このリポジトリ（HTML 版）には以下のコードが含まれています。

* [jQuery](https://jquery.org/license/)（MIT License）
* [jQuery Timer plugin](http://www.mattptr.net/)（BSD License）
* [Bootstrap](https://github.com/twbs/bootstrap/blob/master/LICENSE)（MIT License）
* [DOMPurify](https://github.com/cure53/DOMPurify)（Apache-2.0 License）

および、以下を含みます。

* 改変版 [Roboto](https://fonts.google.com/specimen/Roboto/about) フォント
  * 時刻表示でコロンを適切な位置に表示するため、「コロン」を「fancy colon」に差し替えたものです。Roboto は Apache-2.0 License の下でライセンスされています。この改変は元のフォントライセンスを変更するものではありません。

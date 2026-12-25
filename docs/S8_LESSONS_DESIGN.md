# ネットワークの基礎とセキュリティの 9 教材の設計

- 作成：2026-12-26、Claude Code。範囲は [CURRICULUM.md](CURRICULUM.md)（Gemini の作成）。
- 分担：学ぶ内容・用語・問題の案・手計算の例の原稿は Gemini（`docs/content/sec-s8/`）。計算・画面・問題の生成・テスト・文章の仕上げ・出典の確認は Claude Code。
- 部屋：情報棟に、ネットワーク室・情報セキュリティ室・暗号室・安全な設計室の 4 部屋。
- 形はほかの教材と同じ（理論 → 予測 → 実験 → 比較 → 確認問題、黒板に平らな図）。

## 安全のための約束

利用者の指示：「実際の外部システムを攻撃する機能ではなく、アプリ内部の安全な仮想環境で再現」「攻撃の原理を理解することと、防御方法を身につけることを目的に」。

- すべての計算はアプリの中だけで終わる。**外のネットワークにはつながず、ファイルもほかのプログラムも操作しない。**
- 学ぶ人が自由に文を打ちこむ欄は無い。入力の例は、選べるものだけ。
- 実際に使える攻撃の文や手順は載せない。問い合わせの言葉は架空の日本語、書きこみの例は文字を強調するだけのもの、メモリはただのマス目。
- 番地と名前は、説明用に予約されたもの（RFC 5737 など）か、架空のもの。学校・人・記録もすべて架空。
- どの教材も、弱い作りと守った作りを比べ、守り方で終わる。
- 暗号の数は、手で計算できる学習用の小さな数。「実際にこのまま使ってはいけない」と画面に書く。

## 教材と出典（出典は 2026-12-26 に本文を開いて確かめた）

| 教材 | 部屋 | 学ぶこと | 出典 | 簡単にした所 |
|---|---|---|---|---|
| ネットワークの基礎 | ネットワーク室 | データは小さなパケットに分けられ、番地を頼りに運ばれ、届いたかどうかを確かめながら組み立て直される。IPv4 の番地、包み方、道の選び方、TCP の確認応答を、数を変えて確かめる。 | [RFC 791：Internet Protocol](https://www.rfc-editor.org/rfc/rfc791)、[RFC 9293：Transmission Control Protocol](https://www.rfc-editor.org/rfc/rfc9293)、[RFC 4632：CIDR（番地の割り当てと経路の集約）](https://www.rfc-editor.org/rfc/rfc4632)、[RFC 1812：IPv4 ルータの要件（最長一致）](https://www.rfc-editor.org/rfc/rfc1812)、[RFC 5737：説明用に予約された IPv4 の番地](https://www.rfc-editor.org/rfc/rfc5737) | IP・TCP のオプションと、短いフレームの詰め物は扱わない。TCP は 3 つのデータと 1 回の消失だけを扱う。IPv6、名前から番地を調べるしくみ（DNS）は扱わない |
| 情報セキュリティの3要素とリスク管理 | 情報セキュリティ室 | 守りたいものを見つけ、何がどのくらい危ないかを見積もり、限られた予算で対策を選ぶ。架空の学校の 4 つの資産を例に、リスクの表と年間の予想損失で考え方を身につける。 | [NIST FIPS 199：機密性・完全性・可用性と影響の段階](https://nvlpubs.nist.gov/nistpubs/FIPS/NIST.FIPS.199.pdf)、[NIST SP 800-30 Rev. 1：リスクアセスメントの手引き](https://nvlpubs.nist.gov/nistpubs/Legacy/SP/nistspecialpublication800-30r1.pdf)、[NIST Cybersecurity Framework 2.0](https://nvlpubs.nist.gov/nistpubs/CSWP/NIST.CSWP.29.pdf)、[NIST IR 8286A：1 回の予想損失（SLE）と年間の予想損失（ALE）](https://nvlpubs.nist.gov/nistpubs/ir/2021/NIST.IR.8286A.pdf) | 点数・金額・対策の効果は架空の値。対策どうしの影響や、不確かさの幅は扱わない |
| 認証とアクセス制御 | 情報セキュリティ室 | だれなのかを確かめる「認証」と、何をしてよいかを決める「認可」。パスワードの強さ、安全な保存、最小限の権限、多要素認証を、数えながら確かめる。 | [NIST SP 800-63B-4：認証と認証器の管理](https://pages.nist.gov/800-63-4/sp800-63b.html)、[OWASP：Password Storage Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html)、[OWASP：Authorization Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Authorization_Cheat_Sheet.html)、[NIST SP 800-162：属性によるアクセス制御（役割による方法との比較）](https://nvlpubs.nist.gov/nistpubs/SpecialPublications/NIST.SP.800-162.pdf) | パスワードは無作為に選んだものとする。1 秒に試せる回数は仮の値。保存した値の見本は、しくみを見せるためのもの |
| 共通鍵暗号とハッシュ関数 | 暗号室 | 同じ鍵で閉じて開ける共通鍵暗号と、データの短い要約を作るハッシュ関数。模様が残る暗号の使い方、書き換えに気づく方法、偶然の一致が起こる件数を、小さなモデルで確かめる。 | [NIST SP 800-38A：ブロック暗号のモード](https://nvlpubs.nist.gov/nistpubs/Legacy/SP/nistspecialpublication800-38a.pdf)、[NIST FIPS 180-4：SHA-256](https://nvlpubs.nist.gov/nistpubs/FIPS/NIST.FIPS.180-4.pdf)、[RFC 2104：HMAC](https://www.rfc-editor.org/rfc/rfc2104)、[RFC 8446：TLS 1.3（認証つき暗号の使い方）](https://www.rfc-editor.org/rfc/rfc8446) | 暗号モードの図は 8 ビットの学習用の暗号。長さをそろえる詰め物と、鍵の作り方・保管は扱わない。ハッシュ値はかたよりなく出ると考える |
| 公開鍵暗号とデジタル署名 | 暗号室 | 公開してよい鍵と、秘密にする鍵の 2 つを使う方法。鍵の共有、暗号化、署名、証明書の確認を、手で計算できる小さな数で最後まで追う。 | [RFC 2631：Diffie-Hellman Key Agreement Method](https://www.rfc-editor.org/rfc/rfc2631)、[RFC 8017：PKCS #1：RSA 暗号](https://www.rfc-editor.org/rfc/rfc8017)、[RFC 5280：X.509 公開鍵証明書の確認](https://www.rfc-editor.org/rfc/rfc5280) | p、q、g は手で計算できる小さな数。パディングの無い RSA。証明書の期限は年だけ。失効の確認は扱わない |
| ネットワーク防御と通信の保護 | 安全な設計室 | 必要な通信だけを通し、もし破られても広がらないように区域を分け、通信の中身を守る。規則の順番、返りの通信、DMZ、TLS のはたらきを図で確かめる。 | [NIST SP 800-41 Rev. 1：ファイアウォールの手引き](https://nvlpubs.nist.gov/nistpubs/Legacy/SP/nistspecialpublication800-41r1.pdf)、[RFC 8446：TLS 1.3](https://www.rfc-editor.org/rfc/rfc8446)、[RFC 9293：TCP](https://www.rfc-editor.org/rfc/rfc9293) | 架空の 3 つの区域と、少ない規則だけを扱う。規則の細かい働きは製品によって違う。TLS の再開や、名前を隠す拡張は扱わない |
| Web アプリケーションの防御原理 | 安全な設計室 | 入力された文字を、命令や構造として読ませない。命令とデータを分ける、出す所に合わせて書きかえる、要求が本人の意思かを確かめる、という 3 つの守りを、架空の小さなサイトで確かめる。 | [OWASP：SQL Injection Prevention Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/SQL_Injection_Prevention_Cheat_Sheet.html)、[OWASP：Cross Site Scripting Prevention Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Cross_Site_Scripting_Prevention_Cheat_Sheet.html)、[OWASP：Cross-Site Request Forgery Prevention Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Cross-Site_Request_Forgery_Prevention_Cheat_Sheet.html)、[OWASP：Authorization Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Authorization_Cheat_Sheet.html)、[IPA：安全なウェブサイトの作り方](https://www.ipa.go.jp/security/vuln/websecurity/about.html) | 架空の問い合わせの言葉と、5 つの記号だけを扱う。本文と、引用符で囲んだ属性だけを扱う。要求は POST で送る変更だけを考える |
| ソフトウェアとメモリの安全設計 | 安全な設計室 | 書く前に広さを確かめる。大きさの計算があふれないようにする。使っている部品を新しく保つ。ソフトウェアを安全にする 3 つの習慣を、数字と図で確かめる。 | [MITRE CWE-787：範囲の外への書きこみ](https://cwe.mitre.org/data/definitions/787.html)、[MITRE CWE-190：整数のオーバーフロー](https://cwe.mitre.org/data/definitions/190.html)、[MITRE CWE-1395：弱点のある他者の部品への依存](https://cwe.mitre.org/data/definitions/1395.html) | メモリは番号の付いたマスとして扱う。整数はいつも折り返すものとする。部品は 5 つの架空のもの |
| インシデント対応とログ分析 | 情報セキュリティ室 | 困ったことは、いつか起きる。記録を読んで気づき、広がりを止め、控えから元に戻し、次に生かす。架空の学校の記録と計画で、順番と理由を確かめる。 | [NIST SP 800-61 Rev. 3：インシデント対応](https://nvlpubs.nist.gov/nistpubs/SpecialPublications/NIST.SP.800-61r3.pdf)、[NIST SP 800-34 Rev. 1：緊急時対応計画（RPO・RTO）](https://nvlpubs.nist.gov/nistpubs/Legacy/SP/nistspecialpublication800-34r1.pdf)、[NIST SP 800-92：ログ管理](https://nvlpubs.nist.gov/nistpubs/Legacy/SP/nistspecialpublication800-92.pdf)、[CISA：Back Up Business Data](https://www.cisa.gov/audiences/small-and-medium-businesses/secure-your-business/back-up-business-data) | 12 行の架空のログだけを扱う。影響は一定の速さで広がるものとする。すぐに気づいたものとして、止まる時間を数える |

## 計算と確かめ方

- 計算：`ILW.Models.Info` の `Networks`（番地・フレーム・経路・TCP の番号）と `Security`。
- SHA-256 と HMAC は自分で書いたものを .NET の標準の実装と比べる。折り返す計算は C# の型変換と、ファイアウォールの「使われない行」はすべての通信の総当たりと比べる。
- 原稿の手計算の例はすべてテストに入れた。確認問題は、画面に出る文だけを読んで別の方法で解き直す。

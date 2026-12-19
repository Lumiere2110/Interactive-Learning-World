using System.Collections.Generic;

namespace ILW.Tests.Pure.CodeLab
{
    /// <summary>
    /// gcc と比べる小さなプログラム（設計書 8 章の 1）。どれも未定義動作を含まず、評価の順が決まっていない書き方もしない。
    /// 1 つのプログラムで 1 つの機能をまとめて調べる。
    /// </summary>
    public static class CLangPrograms
    {
        private const string H = "#include <stdio.h>\n#include <stdlib.h>\n#include <string.h>\n";

        private static CLangCheck.Program P(string name, string body, string input = "") => new CLangCheck.Program(name, H + body, input);

        public static IEnumerable<CLangCheck.Program> All()
        {
            yield return P("hello", @"int main(void) { printf(""hello, world\n""); return 0; }");
            yield return P("exit-code", @"int main(void) { printf(""x""); return 7; }");
            yield return P("main-falls-off", @"int main(void) { printf(""a\n""); }");
            yield return P("arith", @"
int main(void)
{
    int a = 17, b = 5, c = -17, d = -5;
    printf(""%d %d %d %d %d\n"", a + b, a - b, a * b, a / b, a % b);
    printf(""%d %d %d %d\n"", c / b, c % b, a / d, a % d);
    printf(""%d %d\n"", c / d, c % d);
    printf(""%d %d %d\n"", 2147483647, -2147483647 - 1, -(-2147483647));
    printf(""%d\n"", 1 + 2 * 3 - 4 / 2 % 3);
    printf(""%d %d\n"", (1 + 2) * 3, 10 - 3 - 2);
    return 0;
}");
            yield return P("compare-logic", @"
int main(void)
{
    int a = 3, b = 7;
    printf(""%d %d %d %d %d %d\n"", a < b, a > b, a <= 3, b >= 8, a == 3, a != 3);
    printf(""%d %d %d %d\n"", a && b, a && 0, 0 || b, 0 || 0);
    printf(""%d %d %d\n"", !a, !0, !!b);
    printf(""%d\n"", a < b == 1);
    return 0;
}");
            yield return P("short-circuit", @"
int calls;
int f(int v) { calls++; return v; }
int main(void)
{
    int r;
    calls = 0; r = f(0) && f(1); printf(""%d %d\n"", r, calls);
    calls = 0; r = f(1) && f(0); printf(""%d %d\n"", r, calls);
    calls = 0; r = f(1) || f(1); printf(""%d %d\n"", r, calls);
    calls = 0; r = f(0) || f(2); printf(""%d %d\n"", r, calls);
    calls = 0; r = f(0) ? f(5) : f(6); printf(""%d %d\n"", r, calls);
    return 0;
}");
            yield return P("bits", @"
int main(void)
{
    int a = 12, b = 10;
    printf(""%d %d %d %d\n"", a & b, a | b, a ^ b, ~a);
    printf(""%d %d %d\n"", 1 << 0, 1 << 10, 1 << 30);
    printf(""%d %d\n"", 1000 >> 3, 255 >> 7);
    printf(""%d\n"", (5 & 3) == 1);
    return 0;
}");
            yield return P("char-math", @"
int main(void)
{
    char c = 'A';
    char d = 127;
    int k;
    c = c + 2;
    printf(""%c %d\n"", c, c);
    d = d + 1;
    printf(""%d\n"", d);
    d = 300;
    printf(""%d\n"", d);
    c = 'a';
    for (k = 0; k < 5; k++) { putchar(c); c++; }
    putchar('\n');
    printf(""%d %d %d\n"", '0', '\n', 'z' - 'a');
    return 0;
}");
            yield return P("increments", @"
int main(void)
{
    int i = 5, j, k;
    j = i++;
    printf(""%d %d\n"", i, j);
    j = ++i;
    printf(""%d %d\n"", i, j);
    j = i--;
    printf(""%d %d\n"", i, j);
    j = --i;
    printf(""%d %d\n"", i, j);
    k = 3;
    k += 4; printf(""%d\n"", k);
    k -= 10; printf(""%d\n"", k);
    k *= -6; printf(""%d\n"", k);
    k /= 4; printf(""%d\n"", k);
    k %= 4; printf(""%d\n"", k);
    k <<= 3; printf(""%d\n"", k);
    k >>= 1; printf(""%d\n"", k);
    k |= 5; printf(""%d\n"", k);
    k &= 6; printf(""%d\n"", k);
    k ^= 15; printf(""%d\n"", k);
    return 0;
}");
            yield return P("loops", @"
int main(void)
{
    int i, j, s = 0;
    for (i = 0; i < 10; i++) {
        if (i == 3) continue;
        if (i == 8) break;
        s += i;
    }
    printf(""%d\n"", s);
    i = 0;
    while (i < 5) { printf(""%d "", i); i += 2; }
    printf(""\n"");
    i = 10;
    do { printf(""%d "", i); i--; } while (i > 7);
    printf(""\n"");
    i = 100;
    do { printf(""once\n""); } while (i < 0);
    for (i = 1; i <= 3; i++)
        for (j = 1; j <= 3; j++) {
            if (j > i) break;
            printf(""%d"", i * j);
        }
    printf(""\n"");
    for (int k = 0; k < 3; k++) printf(""[%d]"", k);
    printf(""\n"");
    for (;;) { s++; if (s > 30) break; }
    printf(""%d\n"", s);
    i = 0;
    do { i++; if (i == 2) continue; printf(""d%d "", i); } while (i < 4);
    printf(""\n"");
    return 0;
}");
            yield return P("if-else", @"
int sign(int x)
{
    if (x > 0) return 1;
    else if (x < 0) return -1;
    else return 0;
}
int main(void)
{
    int x = 5;
    printf(""%d %d %d\n"", sign(9), sign(-4), sign(0));
    if (x > 3)
        if (x > 10) printf(""big\n"");
        else printf(""medium\n"");
    if (x) printf(""nonzero\n"");
    return 0;
}");
            yield return P("ternary-comma", @"
int main(void)
{
    int a = 4, b = 9, m, i, j;
    m = a > b ? a : b;
    printf(""%d\n"", m);
    printf(""%d\n"", a < b ? a < 0 ? -1 : 1 : 2);
    for (i = 0, j = 10; i < j; i++, j--) ;
    printf(""%d %d\n"", i, j);
    m = (a = 2, a + 3);
    printf(""%d %d\n"", a, m);
    return 0;
}");
            yield return P("recursion", @"
int fact(int n) { return n <= 1 ? 1 : n * fact(n - 1); }
int fib(int n) { if (n < 2) return n; return fib(n - 1) + fib(n - 2); }
int ack(int m, int n)
{
    if (m == 0) return n + 1;
    if (n == 0) return ack(m - 1, 1);
    return ack(m - 1, ack(m, n - 1));
}
int is_even(int n);
int is_odd(int n) { return n == 0 ? 0 : is_even(n - 1); }
int is_even(int n) { return n == 0 ? 1 : is_odd(n - 1); }
int main(void)
{
    int i;
    for (i = 0; i <= 12; i++) printf(""%d "", fact(i));
    printf(""\n"");
    for (i = 0; i <= 20; i++) printf(""%d "", fib(i));
    printf(""\n%d %d\n"", ack(2, 3), ack(3, 3));
    printf(""%d %d\n"", is_even(10), is_odd(7));
    return 0;
}");
            yield return P("arrays", @"
#define N 8
int g[N];
int h[5] = {1, 2, 3};
int sum(int a[], int n) { int s = 0, i; for (i = 0; i < n; i++) s += a[i]; return s; }
void fill(int *a, int n, int v) { int i; for (i = 0; i < n; i++) a[i] = v + i; }
int main(void)
{
    int a[N];
    int b[] = {5, 4, 3, 2, 1};
    int c[6] = {9};
    int i;
    for (i = 0; i < N; i++) a[i] = i * i;
    printf(""%d %d %d\n"", sum(a, N), sum(b, 5), sum(c, 6));
    for (i = 0; i < 5; i++) printf(""%d "", h[i]);
    printf(""\n"");
    fill(g, N, 10);
    for (i = 0; i < N; i++) printf(""%d "", g[i]);
    printf(""\n%d %d\n"", (int)sizeof(a), (int)(sizeof(b) / sizeof(b[0])));
    printf(""%d\n"", 2[b]);
    return 0;
}");
            yield return P("matrix", @"
#define R 3
#define C 4
int m[R][C];
int t[C][R];
int id[3][3] = {{1, 0, 0}, {0, 1, 0}, {0, 0, 1}};
void show(int a[][C], int rows)
{
    int i, j;
    for (i = 0; i < rows; i++) { for (j = 0; j < C; j++) printf(""%3d"", a[i][j]); printf(""\n""); }
}
int main(void)
{
    int i, j;
    int loc[2][3] = {{1, 2}, {4}};
    for (i = 0; i < R; i++) for (j = 0; j < C; j++) m[i][j] = i * 10 + j;
    for (i = 0; i < R; i++) for (j = 0; j < C; j++) t[j][i] = m[i][j];
    show(m, R);
    for (i = 0; i < C; i++) { for (j = 0; j < R; j++) printf(""%d "", t[i][j]); printf(""\n""); }
    for (i = 0; i < 2; i++) for (j = 0; j < 3; j++) printf(""%d"", loc[i][j]);
    printf(""\n%d %d %d\n"", id[1][1], id[2][0], (int)sizeof(m));
    return 0;
}");
            yield return P("strings", @"
char word[] = ""abc"";
char buf[10] = ""hi"";
int count(char *s, char c) { int n = 0; while (*s) { if (*s == c) n++; s++; } return n; }
void reverse(char *s)
{
    int i = 0, j = (int)strlen(s) - 1;
    while (i < j) { char t = s[i]; s[i] = s[j]; s[j] = t; i++; j--; }
}
int main(void)
{
    char s[] = ""hello world"";
    char *p = ""literal"";
    printf(""%s %d\n"", word, (int)sizeof(word));
    printf(""%s|%s|%d\n"", buf, p, (int)strlen(p));
    printf(""%d\n"", count(s, 'o'));
    reverse(s);
    printf(""%s\n"", s);
    buf[2] = '!'; buf[3] = 0;
    printf(""%s\n"", buf);
    printf(""%c%c\n"", p[0], *(p + 3));
    printf(""[%5s][%-5s][%s]\n"", ""ab"", ""cd"", """");
    printf(""日本語も出せる\n"");
    return 0;
}");
            yield return P("printf-format", @"
int main(void)
{
    printf(""[%5d][%-5d][%05d][%d]\n"", 42, 42, 42, -42);
    printf(""[%05d][%3d][%-4d|]\n"", -42, 123456, -7);
    printf(""[%c][%3c][%-3c]\n"", 'x', 'y', 'z');
    printf(""100%%\n"");
    printf(""%d%d%d\n"", 1, 2, 3);
    printf(""%d\n"", printf(""abc\n""));
    return 0;
}");
            yield return P("pointers", @"
void swap(int *a, int *b) { int t = *a; *a = *b; *b = t; }
int *max_of(int *a, int n) { int *best = a, i; for (i = 1; i < n; i++) if (a[i] > *best) best = &a[i]; return best; }
int main(void)
{
    int x = 1, y = 2;
    int arr[5] = {3, 9, 4, 9, 1};
    int *p = arr, *q = &arr[4];
    int **pp = &p;
    swap(&x, &y);
    printf(""%d %d\n"", x, y);
    printf(""%d %d %d\n"", *p, *(p + 2), (int)(q - p));
    printf(""%d %d\n"", p < q, p == arr);
    printf(""%d\n"", (int)(max_of(arr, 5) - arr));
    **pp = 50;
    printf(""%d\n"", arr[0]);
    p++; *p += 1; printf(""%d\n"", arr[1]);
    q--; printf(""%d\n"", *q);
    for (p = arr; p < arr + 5; p++) printf(""%d "", *p);
    printf(""\n"");
    p = NULL;
    printf(""%d %d\n"", p == NULL, !p);
    if (p) printf(""no\n""); else printf(""null\n"");
    return 0;
}");
            yield return P("structs", @"
struct point { int x; int y; };
struct rect { struct point a; struct point b; char tag; };
struct point pts[3] = {{1, 2}, {3, 4}};
int area(struct rect *r) { return (r->b.x - r->a.x) * (r->b.y - r->a.y); }
void move(struct point *p, int dx) { p->x += dx; (*p).y -= dx; }
int main(void)
{
    struct rect r;
    struct point t;
    r.a.x = 1; r.a.y = 2; r.b.x = 5; r.b.y = 7; r.tag = 'R';
    printf(""%d %c\n"", area(&r), r.tag);
    move(&r.a, 3);
    printf(""%d %d\n"", r.a.x, r.a.y);
    t = pts[1];
    pts[1] = pts[0];
    pts[0] = t;
    printf(""%d %d %d %d %d %d\n"", pts[0].x, pts[0].y, pts[1].x, pts[1].y, pts[2].x, pts[2].y);
    printf(""%d %d\n"", (int)sizeof(struct point), (int)sizeof(struct rect));
    {
        struct point u = {7, 8};
        struct point v = u;
        v.x = 0;
        printf(""%d %d %d\n"", u.x, v.x, v.y);
    }
    return 0;
}");
            yield return P("linked-list", @"
struct node { int value; struct node *next; };
struct node *head = NULL;
void push(int v) { struct node *n = malloc(sizeof(struct node)); n->value = v; n->next = head; head = n; }
int pop(void) { struct node *n = head; int v; if (n == NULL) return -1; v = n->value; head = n->next; free(n); return v; }
void reverse(void)
{
    struct node *prev = NULL, *cur = head, *nx;
    while (cur != NULL) { nx = cur->next; cur->next = prev; prev = cur; cur = nx; }
    head = prev;
}
int main(void)
{
    int i;
    struct node *p;
    for (i = 1; i <= 5; i++) push(i * 10);
    for (p = head; p != NULL; p = p->next) printf(""%d "", p->value);
    printf(""\n"");
    reverse();
    for (p = head; p; p = p->next) printf(""%d "", p->value);
    printf(""\n"");
    while (head != NULL) printf(""%d "", pop());
    printf(""%d\n"", pop());
    return 0;
}");
            yield return P("bst", @"
struct node { int key; struct node *left, *right; };
struct node *insert(struct node *t, int k)
{
    if (t == NULL) { t = (struct node *)malloc(sizeof(struct node)); t->key = k; t->left = NULL; t->right = NULL; return t; }
    if (k < t->key) t->left = insert(t->left, k);
    else if (k > t->key) t->right = insert(t->right, k);
    return t;
}
void inorder(struct node *t) { if (t == NULL) return; inorder(t->left); printf(""%d "", t->key); inorder(t->right); }
int height(struct node *t) { int l, r; if (!t) return 0; l = height(t->left); r = height(t->right); return 1 + (l > r ? l : r); }
void destroy(struct node *t) { if (t == NULL) return; destroy(t->left); destroy(t->right); free(t); }
int main(void)
{
    int keys[] = {50, 30, 70, 20, 40, 60, 80, 35, 45, 65};
    int i;
    struct node *root = NULL;
    for (i = 0; i < 10; i++) root = insert(root, keys[i]);
    inorder(root);
    printf(""\nheight %d\n"", height(root));
    destroy(root);
    return 0;
}");
            yield return P("static-locals", @"
int counter(void) { static int n = 0; n++; return n; }
int other(void) { static int n = 100; return n--; }
int main(void)
{
    int i;
    for (i = 0; i < 4; i++) printf(""%d "", counter());
    for (i = 0; i < 3; i++) printf(""%d "", other());
    printf(""\n"");
    return 0;
}");
            yield return P("globals-init", @"
#define SIZE 4
int a = 3;
int b = SIZE * 2 + 1;
int c;
int arr[SIZE] = {1, -1};
char letters[5] = {'a', 'b'};
int *ptr = NULL;
char *msg = ""global"";
int main(void)
{
    printf(""%d %d %d %d %d %d %d\n"", a, b, c, arr[0], arr[1], arr[2], arr[3]);
    printf(""%c%c%d %d %s\n"", letters[0], letters[1], letters[2], ptr == NULL, msg);
    return 0;
}");
            yield return P("scanf-sum", @"
int main(void)
{
    int n, i, x, s = 0, r;
    if (scanf(""%d"", &n) != 1) return 1;
    for (i = 0; i < n; i++) { if (scanf(""%d"", &x) != 1) return 2; s += x; }
    printf(""%d\n"", s);
    r = scanf(""%d"", &x);
    printf(""%d\n"", r);
    return 0;
}", "5\n1 2 3\n-4 10\n");
            yield return P("scanf-pairs", @"
int main(void)
{
    int a, b, c = 0;
    while (scanf(""%d %d"", &a, &b) == 2) { printf(""%d\n"", a * b); c++; }
    printf(""%d pairs\n"", c);
    return 0;
}", "2 3\n4 5\n6 7\n8");
            yield return P("sorting", @"
void bubble(int a[], int n)
{
    int i, j, t;
    for (i = 0; i < n - 1; i++)
        for (j = 0; j < n - 1 - i; j++)
            if (a[j] > a[j + 1]) { t = a[j]; a[j] = a[j + 1]; a[j + 1] = t; }
}
void quick(int a[], int lo, int hi)
{
    int p, i, j, t;
    if (lo >= hi) return;
    p = a[hi]; i = lo;
    for (j = lo; j < hi; j++) if (a[j] < p) { t = a[i]; a[i] = a[j]; a[j] = t; i++; }
    t = a[i]; a[i] = a[hi]; a[hi] = t;
    quick(a, lo, i - 1);
    quick(a, i + 1, hi);
}
int main(void)
{
    int a[] = {5, -2, 9, 0, 3, 3, 8, -7, 1};
    int b[] = {5, -2, 9, 0, 3, 3, 8, -7, 1};
    int i;
    bubble(a, 9);
    quick(b, 0, 8);
    for (i = 0; i < 9; i++) printf(""%d%c"", a[i], i == 8 ? '\n' : ' ');
    for (i = 0; i < 9; i++) printf(""%d%c"", b[i], i == 8 ? '\n' : ' ');
    return 0;
}");
            yield return P("void-casts-sizeof", @"
int g(int x) { return x * 2; }
int main(void)
{
    int x = 5;
    char c;
    int *p;
    (void)g(3);
    (void)x;
    printf(""%d %d %d %d\n"", (int)sizeof(int), (int)sizeof(char), (int)sizeof(int *), (int)sizeof(c));
    printf(""%d %d\n"", (int)sizeof x, (int)sizeof(p));
    printf(""%d %d\n"", (char)300, (int)'A');
    return 0;
}");
            yield return P("pointer-to-pointer", @"
void set(int **pp, int *target) { *pp = target; }
int main(void)
{
    int a = 1, b = 2;
    int *p = &a;
    set(&p, &b);
    *p = 20;
    printf(""%d %d\n"", a, b);
    return 0;
}");
            yield return P("heap-array", @"
int main(void)
{
    int n = 6, i;
    int *a = malloc(n * sizeof(int));
    char *s = malloc(4);
    for (i = 0; i < n; i++) a[i] = n - i;
    for (i = 0; i < n; i++) printf(""%d "", a[i]);
    s[0] = 'o'; s[1] = 'k'; s[2] = '\n'; s[3] = 0;
    printf(""%s"", s);
    free(a);
    free(s);
    free(NULL);
    return 0;
}");
            yield return P("block-scope", @"
int x = 1;
int main(void)
{
    int x = 2;
    printf(""%d\n"", x);
    {
        int x = 3;
        printf(""%d\n"", x);
    }
    printf(""%d\n"", x);
    {
        int i;
        for (i = 0; i < 3; i++) { int y = i * 2; printf(""%d"", y); }
    }
    printf(""\n"");
    return 0;
}");
            yield return P("char-array-2d", @"
char grid[3][4] = {""abc"", ""de"", ""f""};
int main(void)
{
    int i;
    for (i = 0; i < 3; i++) printf(""%s|"", grid[i]);
    printf(""\n%d\n"", (int)sizeof(grid));
    grid[1][2] = 'X'; grid[1][3] = 0;
    printf(""%s\n"", grid[1]);
    return 0;
}");
            yield return P("hex-octal-escapes", @"
int main(void)
{
    printf(""%d %d %d %d\n"", 0x1F, 0xff, 017, 0);
    printf(""a\tb\\c\""d'\n"");
    printf(""%d %d %d\n"", '\0', '\\', '\'');
    return 0;
}");
            yield return P("while-assign", @"
int main(void)
{
    int n = 37, steps = 0;
    while (n != 1) { n = n % 2 == 0 ? n / 2 : 3 * n + 1; steps++; }
    printf(""%d\n"", steps);
    return 0;
}");
            yield return P("primes", @"
#define MAX 100
int sieve[MAX + 1];
int main(void)
{
    int i, j, count = 0;
    for (i = 2; i <= MAX; i++) sieve[i] = 1;
    for (i = 2; i * i <= MAX; i++)
        if (sieve[i])
            for (j = i * i; j <= MAX; j += i) sieve[j] = 0;
    for (i = 2; i <= MAX; i++) if (sieve[i]) { printf(""%d "", i); count++; }
    printf(""\n%d\n"", count);
    return 0;
}");
            yield return P("struct-array-sort", @"
struct edge { int u, v, w; };
struct edge e[5] = {{0, 1, 7}, {1, 2, 3}, {0, 2, 5}, {2, 3, 1}, {1, 3, 9}};
int main(void)
{
    int i, j;
    struct edge t;
    for (i = 0; i < 5; i++)
        for (j = 0; j < 4 - i; j++)
            if (e[j].w > e[j + 1].w) { t = e[j]; e[j] = e[j + 1]; e[j + 1] = t; }
    for (i = 0; i < 5; i++) printf(""%d-%d,%d "", e[i].u, e[i].v, e[i].w);
    printf(""\n"");
    return 0;
}");
            yield return P("negative-mod-loop", @"
int main(void)
{
    int i;
    for (i = -7; i <= 7; i++) printf(""%d:%d,%d "", i, i / 3, i % 3);
    printf(""\n"");
    return 0;
}");
            yield return P("pointer-walk-string", @"
int my_strlen(char *s) { char *p = s; while (*p != '\0') p++; return p - s; }
void copy(char *dst, char *src) { while ((*dst = *src) != 0) { dst++; src++; } }
int main(void)
{
    char a[20];
    copy(a, ""copied text"");
    printf(""%s %d %d\n"", a, my_strlen(a), (int)strlen(a));
    return 0;
}");
            yield return P("queue-ring", @"
#define CAP 4
int q[CAP], head = 0, count = 0;
int enqueue(int v) { if (count == CAP) return 0; q[(head + count) % CAP] = v; count++; return 1; }
int dequeue(void) { int v; if (count == 0) return -1; v = q[head]; head = (head + 1) % CAP; count--; return v; }
int main(void)
{
    int i, r;
    for (i = 1; i <= 6; i++) { r = enqueue(i); printf(""%d"", r); }
    printf(""\n"");
    for (i = 0; i < 3; i++) printf(""%d "", dequeue());
    for (i = 7; i <= 9; i++) enqueue(i);
    while (count > 0) printf(""%d "", dequeue());
    printf(""%d\n"", dequeue());
    return 0;
}");
            yield return P("return-in-loop", @"
int find(int a[], int n, int x) { int i; for (i = 0; i < n; i++) { if (a[i] == x) return i; } return -1; }
int main(void)
{
    int a[] = {4, 8, 15, 16, 23, 42};
    printf(""%d %d %d\n"", find(a, 6, 15), find(a, 6, 42), find(a, 6, 7));
    return 0;
}");
            yield return P("unary-ops", @"
int main(void)
{
    int a = 5;
    printf(""%d %d %d %d\n"", -a, +a, - -a, -(a - 10));
    printf(""%d %d\n"", ~0, ~-1);
    return 0;
}");
            yield return P("deep-recursion-ok", @"
int depth(int n) { if (n == 0) return 0; return 1 + depth(n - 1); }
int main(void) { printf(""%d\n"", depth(900)); return 0; }");
            yield return P("string-compare", @"
int same(char *a, char *b) { while (*a && *a == *b) { a++; b++; } return *a == *b; }
int main(void)
{
    char x[] = ""abc"";
    printf(""%d %d %d\n"", same(x, ""abc""), same(x, ""abd""), same("""", """"));
    return 0;
}");
            yield return P("nested-struct-ptr", @"
struct inner { int v[3]; };
struct outer { struct inner in; struct outer *self; };
int main(void)
{
    struct outer o;
    struct outer *p = &o;
    int i;
    o.self = &o;
    for (i = 0; i < 3; i++) p->in.v[i] = i + 1;
    p->self->in.v[1] = 20;
    printf(""%d %d %d\n"", o.in.v[0], o.in.v[1], o.self->self->in.v[2]);
    return 0;
}");
            yield return P("struct-copy-padding", @"
struct node { int value; struct node *next; };
int main(void)
{
    struct node a, b, list[2];
    a.value = 5; a.next = NULL;
    b = a;
    list[0] = b;
    list[1].value = 9;
    list[1].next = &list[0];
    b = list[1];
    printf(""%d %d %d\n"", b.value, b.next->value, (int)sizeof(struct node));
    return 0;
}");
        }
    }
}

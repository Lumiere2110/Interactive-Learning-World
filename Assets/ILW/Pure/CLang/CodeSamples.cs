using System.Collections.Generic;

namespace ILW.CLang
{
    /// <summary>コード実験室のひな形（読み込んで書き換えて試す）。Stops が null のものは最後まで動き、gcc と同じ出力になることをテストで確かめる。</summary>
    public sealed class CodeSample
    {
        public CodeSample(string id, string title, string note, string source, CErrorKind? stops = null)
        {
            Id = id; Title = title; Note = note; Source = source.Replace("\r\n", "\n"); Stops = stops; // Windows で取り出したソースでも、打てる文字（\n）だけにする
        }

        public string Id { get; }
        public string Title { get; }
        /// <summary>何を試せるか（画面に出す）。</summary>
        public string Note { get; }
        public string Source { get; }
        /// <summary>わざと止まるひな形なら、止まる種類。</summary>
        public CErrorKind? Stops { get; }
    }

    public static class CodeSamples
    {
        public static readonly IReadOnlyList<CodeSample> All = new[]
        {
            new CodeSample("hello", "はじめのプログラム", "printf で文字と数を出す。文字や数を変えて実行してみる。",
@"#include <stdio.h>

int main(void)
{
    int year = 2026;

    printf(""Hello, C!\n"");
    printf(""year = %d\n"", year);
    printf(""1 + 2 = %d\n"", 1 + 2);
    return 0;
}
"),
            new CodeSample("loop", "繰り返し（九九）", "for を 2 つ重ねて九九の表を出す。%3d は 3 文字の幅にそろえる。",
@"#include <stdio.h>

int main(void)
{
    int i, j;

    for (i = 1; i <= 9; i++) {
        for (j = 1; j <= 9; j++) {
            printf(""%3d"", i * j);
        }
        printf(""\n"");
    }
    return 0;
}
"),
            new CodeSample("array", "配列（合計と最大）", "配列の値を変えたり、要素を増やしたりしてみる（N も変える）。",
@"#include <stdio.h>

#define N 6

int main(void)
{
    int a[N] = {31, 4, 15, 92, 6, 53};
    int i, sum = 0, max = a[0];

    for (i = 0; i < N; i++) {
        sum += a[i];
        if (a[i] > max) max = a[i];
    }
    printf(""sum = %d\n"", sum);
    printf(""max = %d\n"", max);
    return 0;
}
"),
            new CodeSample("bubble", "バブルソート", "1 回まわるごとの並びを出す。< を > にすると大きい順になる。",
@"#include <stdio.h>

void show(int a[], int n)
{
    int k;
    for (k = 0; k < n; k++) printf("" %d"", a[k]);
    printf(""\n"");
}

void bubble_sort(int a[], int n)
{
    int i, j, t;
    for (i = 0; i < n - 1; i++) {
        for (j = 0; j < n - 1 - i; j++) {
            if (a[j] > a[j + 1]) {
                t = a[j];
                a[j] = a[j + 1];
                a[j + 1] = t;
            }
        }
        printf(""%d:"", i + 1);
        show(a, n);
    }
}

int main(void)
{
    int a[] = {5, 1, 4, 2, 8};
    printf(""0:"");
    show(a, 5);
    bubble_sort(a, 5);
    return 0;
}
"),
            new CodeSample("recursion", "再帰（階乗とフィボナッチ数）", "関数が自分を呼ぶ。終わる条件（n <= 1 など）を消すと、呼び出しが深すぎて止まる。",
@"#include <stdio.h>

int fact(int n)
{
    if (n <= 1) return 1;
    return n * fact(n - 1);
}

int fib(int n)
{
    if (n < 2) return n;
    return fib(n - 1) + fib(n - 2);
}

int main(void)
{
    int n;
    for (n = 0; n <= 10; n++) {
        printf(""%d! = %d, fib(%d) = %d\n"", n, fact(n), n, fib(n));
    }
    return 0;
}
"),
            new CodeSample("list", "連結リスト（malloc と free）", "malloc でノードを作り、つなぎ、最後に free する。free を消すとお知らせが出る。",
@"#include <stdio.h>
#include <stdlib.h>

struct node {
    int value;
    struct node *next;
};

struct node *push(struct node *head, int v)
{
    struct node *n = malloc(sizeof(struct node));
    n->value = v;
    n->next = head;
    return n;
}

int main(void)
{
    struct node *head = NULL;
    struct node *p;
    int i;

    for (i = 1; i <= 4; i++) head = push(head, i * 10);
    for (p = head; p != NULL; p = p->next) printf(""%d -> "", p->value);
    printf(""NULL\n"");

    while (head != NULL) {
        p = head->next;
        free(head);
        head = p;
    }
    return 0;
}
"),
            new CodeSample("bug-array", "わざと誤り：配列の外", "i <= N にしているので、a[5] を読もうとして止まる。どの行で、なぜ止まるかを見る。",
@"#include <stdio.h>

#define N 5

int main(void)
{
    int a[N] = {1, 2, 3, 4, 5};
    int i, sum = 0;

    for (i = 0; i <= N; i++) {
        sum += a[i];
    }
    printf(""sum = %d\n"", sum);
    return 0;
}
", CErrorKind.Undefined),
            new CodeSample("bug-loop", "わざと誤り：終わらないループ", "i を増やし忘れているので終わらない。命令の数の上限で止まる。",
@"#include <stdio.h>

int main(void)
{
    int i = 0, sum = 0;

    while (i < 10) {
        sum += i;
    }
    printf(""sum = %d\n"", sum);
    return 0;
}
", CErrorKind.Limit),
        };
    }
}

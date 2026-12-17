using System;

// 1レース＝GameBootstrap 1個。画面再描画で回数を増やさない。
internal sealed class ResultExit
{
    bool seen, leaving;
    public void Presented(bool finished, bool testRun)
    {
        if (finished && !testRun) seen = true;
    }

    // 戻り値 true は、その場で表示を開始して閉じる通知を引き受けたときだけ。
    public void Leave(bool onResults, bool free, Func<Action, bool> tryShow, Action resume)
    {
        if (leaving) return;
        leaving = true;
        bool done = false;
        void Once()
        {
            if (done) return;
            done = true;
            resume();
        }

        if (seen && onResults && free)
        {
            try { if (tryShow(Once)) return; }
            catch (Exception) when (!done) { /* 表示できないときも進む */ }
        }
        Once();
    }
}

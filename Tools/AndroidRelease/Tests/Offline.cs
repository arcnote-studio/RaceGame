using System;

// Standalone test runner. Never compiled by the game, and no store or ad package required.
static class Offline
{
    static int passed;
    static void Expect(bool ok, string check)
    {
        if (!ok) throw new Exception(check);
        passed++;
    }

    static void Main()
    {
        int shown = 0, moved = 0;
        Action close = null;
        bool Display(Action cb) { ++shown; close = cb; return true; }
        void Move() { ++moved; }

        // Outside results, debug shortcuts, unfinished, paid, and never painted.
        void Excluded(string scenario, bool goal = true, bool results = true, bool free = true,
                      bool test = false, bool painted = true)
        {
            var gate = new ResultExit();
            if (painted) gate.Presented(goal, test);
            gate.Leave(results, free, Display, Move);
            Expect(shown == 0, scenario);
        }
        Excluded("retire", goal: false);
        Excluded("purchased", free: false);
        Excluded("not on results", results: false);
        Excluded("developer race", test: true);
        Excluded("no result displayed", painted: false);
        Expect(moved == 5, "excluded races still advance");

        // Practice has the same finish gate, whether leaving for the menu or flying again.
        foreach (string action in new[] { "practice menu", "practice retry" })
        {
            shown = moved = 0;
            var practice = new ResultExit();
            practice.Presented(true, false);
            Expect(shown == 0, action + " waits for exit");
            string destination = null;
            practice.Leave(true, true, Display, () => destination = action);
            practice.Leave(true, true, Display, () => destination = "duplicate tap");
            Expect(shown == 1 && destination == null, action + " shows once");
            close();
            Expect(destination == action, action + " resumes");
        }

        shown = moved = 0;
        for (int race = 0; race < 6; ++race)
        {
            var gate = new ResultExit();
            gate.Presented(true, false);
            gate.Presented(true, false);
            Expect(shown == race, "viewing results or awards");
            gate.Leave(true, true, Display, Move);
            gate.Leave(true, true, Display, Move);
            Expect(shown == race + 1 && moved == race, "double-tap while visible");
            close();
            close();
            gate.Leave(true, true, Display, Move);
            Expect(moved == race + 1 && shown == moved, "one transition per round");
        }

        int expected = moved;
        foreach (var send in new Func<Action, bool>[] {
            cb => false, cb => throw new InvalidOperationException(),
            cb => { cb(); return false; }, cb => { cb(); cb(); return true; }
        })
        {
            var gate = new ResultExit();
            gate.Presented(true, false);
            gate.Leave(true, true, send, Move);
            Expect(moved == ++expected, "failed or unavailable ad");
        }

        var p = new AdRemoval();
        Expect(!p.CanAdvertise && !p.BeginPurchase("JPY", 550), "ownership unknown");
        p.NoPurchase();
        Expect(p.CanAdvertise && !p.BeginPurchase("JPY", 500), "wrong Japan price");
        Expect(p.BeginPurchase("JPY", 550) && !p.CanAdvertise, "start purchase");
        Expect(!p.BeginPurchase("JPY", 550), "purchase double tap");
        p.NoPurchase();
        Expect(!p.CanAdvertise, "stale empty list during checkout");
        p.Deferred();
        Expect(!p.CanAdvertise && p.Status == AdRemoval.State.Deferred, "awaiting payment");
        Expect(!p.Grant("other", true) && !p.Grant("remove_ads", false), "wrong or invalid order");
        Expect(p.Grant("remove_ads", true), "verified delivery");
        p.NoPurchase(); p.Failed();
        Expect(p.Status == AdRemoval.State.Owned && !p.CanAdvertise, "delivery preserved");
        var reinstall = new AdRemoval();
        reinstall.Grant("remove_ads", true);
        Expect(!reinstall.CanAdvertise && !reinstall.CanBuy("JPY", 550), "restore");
        reinstall.Check(); reinstall.Failed();
        Expect(!reinstall.CanAdvertise && !reinstall.CanBuy("JPY", 550), "offline");
        reinstall.Check(); reinstall.NoPurchase();
        Expect(reinstall.CanAdvertise, "authoritative refresh after refund");
        foreach (int code in new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7 })
        {
            p.Sync(code);
            Expect(p.CanAdvertise == (code == 1 || code == 6), "native state " + code);
            Expect(!p.CanBuy("USD", 550), "Japan only");
        }
        Console.WriteLine("PASS: " + passed + " offline result and purchase assertions.");
    }
}

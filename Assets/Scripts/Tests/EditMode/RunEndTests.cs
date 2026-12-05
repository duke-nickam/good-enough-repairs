using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    // Tests of the run end screen state: both outcomes, the closing line, the
    // numbers, and Play again starting a new run.
    public class RunEndTests
    {
        private const string WinLine = "WIN LINE";
        private const string LoseLine = "LOSE LINE";

        private static BalanceData MakeBalance(int credits, int upkeep, int price, int ships)
        {
            DayBalance[] days = new DayBalance[7];
            for (int i = 0; i < days.Length; i++)
            {
                days[i] = new DayBalance
                {
                    day = i + 1,
                    type = "quiet",
                    ships = ships,
                    junkParts = 7,
                    weakPartsMin = 1,
                    weakPartsMax = 1,
                    fighterWeakConditionMin = 62,
                    fighterWeakConditionMax = 69,
                    freighterWeakConditionMin = 45,
                    freighterWeakConditionMax = 55,
                    healthyConditionMin = 80,
                    healthyConditionMax = 100
                };
            }
            return new BalanceData
            {
                startingCredits = credits,
                newPartPrice = price,
                penaltyPercent = 20,
                scrapPrice = 10,
                upkeep = upkeep,
                playerActionMs = 3000,
                shipTurnoverMs = 5000,
                dayStartLandingMs = 2500,
                slotsPerShip = 5,
                requiredFreighterPercent = 60,
                requiredFighterPercent = 70,
                freighterPayment = new PaymentRange { min = 150, max = 170 },
                fighterPayment = new PaymentRange { min = 200, max = 220 },
                junkyard = new JunkyardBalance { price = 20, usableConditionMin = 70, usableConditionMax = 100 },
                days = days
            };
        }

        private static ContentData MakeContent()
        {
            MechanicLinesFile lines = new MechanicLinesFile
            {
                moments = new MomentLines
                {
                    run_end_win = new[] { WinLine },
                    run_end_bankrupt = new[] { LoseLine }
                }
            };
            string path = Path.Combine(Application.dataPath, "GameData/content/ui_text.json");
            string error;
            UiTextFile ui = ContentLoader.ParseUiText(File.ReadAllText(path), out error);
            Assert.IsNotNull(ui, error);
            return new ContentData(lines, null, null, null, ui);
        }

        private static Run Make(int credits, int upkeep, int price, int ships, int seed)
        {
            return RunFactory.Create(MakeBalance(credits, upkeep, price, ships), MakeContent(), seed);
        }

        private static void ReleaseAll(Run run)
        {
            for (int guard = 0; guard < 100; guard++)
            {
                Ship[] ships = run.Bays.Ships;
                if (ships.Length == 0) return;
                run.Release(ships[0]);
            }
        }

        private static void PlayToTheEnd(Run run, SummaryPanelState summary)
        {
            for (int d = 1; d <= 7; d++)
            {
                run.StartDay();
                ReleaseAll(run);
                if (d < 7) Assert.IsTrue(summary.PressContinue());
            }
        }

        [Test]
        public void WinAfterDaySevenShowsNumbersAndWinLine()
        {
            ContentData content = MakeContent();
            Run run = RunFactory.Create(MakeBalance(100000, 120, 50, 1), content, 1);
            SummaryPanelState summary = new SummaryPanelState();
            RunEndState end = new RunEndState();
            summary.Bind(run, null);
            end.Bind(run, null);

            PlayToTheEnd(run, summary);

            Assert.AreEqual(RunOutcome.Won, run.Outcome);
            Assert.IsTrue(summary.IsOpen);
            Assert.IsFalse(end.IsOpen);

            Assert.IsTrue(summary.PressContinue());
            Assert.IsFalse(summary.IsOpen);
            Assert.IsTrue(end.IsOpen);
            Assert.AreEqual(RunOutcome.Won, end.Shown.Outcome);
            Assert.AreEqual(run.TotalEarned, end.Shown.CreditsEarned);
            Assert.AreEqual(run.ShipsRepaired, end.Shown.ShipsRepaired);
            Assert.AreEqual(WinLine, end.Shown.ClosingLine);
            Assert.AreEqual("run_end_title_win", end.TitleKey);
            Assert.AreEqual("Credits earned: " + run.TotalEarned, end.CreditsText(content));
            Assert.AreEqual("Ships repaired: " + run.ShipsRepaired, end.ShipsText(content));
            Assert.AreEqual(WinLine, end.LineText(content));
            Assert.AreEqual("All days survived", end.TitleText(content));
        }

        [Test]
        public void BankruptcyShowsNumbersAndBankruptLine()
        {
            ContentData content = MakeContent();
            Run run = RunFactory.Create(MakeBalance(0, 120, 250, 1), content, 8);
            SummaryPanelState summary = new SummaryPanelState();
            RunEndState end = new RunEndState();
            summary.Bind(run, null);
            end.Bind(run, null);

            run.StartDay();
            run.Release(run.Bays.Ships[0]);

            Assert.IsTrue(run.IsOver);
            Assert.AreEqual(RunOutcome.Bankrupt, run.Outcome);
            Assert.IsTrue(summary.IsOpen);
            Assert.IsTrue(summary.IsRunOver);
            Assert.IsFalse(end.IsOpen);

            Assert.IsTrue(summary.PressContinue());
            Assert.IsTrue(end.IsOpen);
            Assert.AreEqual(RunOutcome.Bankrupt, end.Shown.Outcome);
            Assert.AreEqual(run.TotalEarned, end.Shown.CreditsEarned);
            Assert.AreEqual(run.ShipsRepaired, end.Shown.ShipsRepaired);
            Assert.AreEqual(LoseLine, end.Shown.ClosingLine);
            Assert.AreEqual("run_end_title_bankrupt", end.TitleKey);
            Assert.AreEqual("Bankrupt", end.TitleText(content));
        }

        [Test]
        public void PlayAgainStartsANewRunAtDayOneWithStartingCredits()
        {
            BalanceData balance = MakeBalance(0, 120, 250, 1);
            ContentData content = MakeContent();
            Run first = RunFactory.Create(balance, content, 8);
            Run second = null;
            RunEndState end = new RunEndState();
            SummaryPanelState summary = new SummaryPanelState();
            summary.Bind(first, null);
            end.Bind(first, () =>
            {
                second = RunFactory.Create(balance, content, 9);
                end.Bind(second, null);
            });

            first.StartDay();
            first.Release(first.Bays.Ships[0]);
            Assert.IsTrue(summary.PressContinue());
            Assert.IsTrue(end.IsOpen);

            Assert.IsTrue(end.PressPlayAgain());

            Assert.IsNotNull(second);
            Assert.IsFalse(end.IsOpen);
            Assert.AreEqual(1, second.Day);
            Assert.AreEqual(RunPhase.BeforeDay, second.Phase);
            Assert.AreEqual(balance.startingCredits, second.Credits);
            Assert.AreEqual(0, second.TotalEarned);
        }

        [Test]
        public void PlayAgainIsRefusedWhileClosed()
        {
            Run run = Make(100000, 120, 50, 1, 3);
            int again = 0;
            RunEndState end = new RunEndState();
            end.Bind(run, () => again++);
            Assert.IsFalse(end.PressPlayAgain());
            Assert.AreEqual(0, again);
        }

        [Test]
        public void OpenRunEndIsRefusedWhileTheRunGoesOn()
        {
            Run run = Make(100000, 120, 50, 1, 4);
            RunResult result = run.OpenRunEnd();
            Assert.IsFalse(result.Success);
            run.StartDay();
            ReleaseAll(run);
            Assert.IsFalse(run.OpenRunEnd().Success);
        }

        [Test]
        public void ClosingLineIsPickedOnceWhenTheRunEnds()
        {
            Run run = Make(0, 120, 250, 1, 8);
            run.StartDay();
            run.Release(run.Bays.Ships[0]);
            Assert.IsNotNull(run.EndSummary);
            string line = run.EndSummary.ClosingLine;
            Assert.AreEqual(LoseLine, line);
            Assert.AreSame(run.EndSummary, run.EndSummary);
        }

        [Test]
        public void EndSummaryIsNullWhileTheRunGoesOn()
        {
            Run run = Make(100000, 120, 50, 1, 5);
            run.StartDay();
            ReleaseAll(run);
            Assert.IsNull(run.EndSummary);
        }
    }
}

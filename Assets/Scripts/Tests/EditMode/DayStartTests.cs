using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    public class DayStartTests
    {
        private BalanceData balance;
        private ContentData content;

        [SetUp]
        public void SetUp()
        {
            string json = File.ReadAllText(Path.Combine(Application.dataPath, "GameData/balance.json"));
            string error;
            BalanceData loaded = BalanceLoader.Parse(json, out error);
            Assert.IsNotNull(loaded, error);

            // A copy with plenty of credits and one ship a day, so a day ends fast
            // and a run never goes bankrupt in these tests.
            balance = JsonUtility.FromJson<BalanceData>(JsonUtility.ToJson(loaded));
            balance.startingCredits = 100000;
            for (int i = 0; i < balance.days.Length; i++)
            {
                if (balance.days[i] != null) balance.days[i].ships = 1;
            }

            DayBriefsFile briefs = new DayBriefsFile
            {
                days = new[]
                {
                    new DayBrief { day = 1, type = "quiet", reason = "Brief one" },
                    new DayBrief { day = 2, type = "busy", reason = "Brief two" }
                }
            };
            UiTextFile ui = new UiTextFile
            {
                entries = new[]
                {
                    new UiTextEntry { key = DayStartState.TitleKey, text = "Day {0}" },
                    new UiTextEntry { key = "day_type_quiet", text = "Quiet day" }
                }
            };
            content = new ContentData(null, briefs, null, null, ui);
        }

        private Run NewRun()
        {
            return RunFactory.Create(balance, content, 1);
        }

        private static int DockedCount(Run run)
        {
            int n = 0;
            for (int b = 0; b < GameRules.DockingBays; b++)
            {
                if (run.Bays.GetShip(b) != null) n++;
            }
            return n;
        }

        private static void FinishDay(Run run)
        {
            for (int b = 0; b < GameRules.DockingBays; b++)
            {
                Ship ship = run.Bays.GetShip(b);
                if (ship != null) run.Release(ship);
            }
        }

        [Test]
        public void OpensWithDayNumberTypeAndBrief()
        {
            Run run = NewRun();
            DayStartState state = new DayStartState();
            state.Bind(run, null);

            Assert.IsTrue(state.IsOpen);
            Assert.AreEqual(1, state.Day);
            Assert.AreEqual("Day 1", state.TitleText(content));
            Assert.AreEqual("Quiet day", state.TypeText(content));
            Assert.AreEqual("Brief one", state.BriefText(content));
        }

        [Test]
        public void NothingHappensBeforeStart()
        {
            Run run = NewRun();
            int credits = run.Credits;
            DayStartState state = new DayStartState();
            state.Bind(run, null);

            Assert.AreEqual(RunPhase.BeforeDay, run.Phase);
            Assert.AreEqual(credits, run.Credits);
            Assert.AreEqual(0, DockedCount(run));
        }

        [Test]
        public void StartBeginsTheDay()
        {
            Run run = NewRun();
            int credits = run.Credits;
            bool started = false;
            DayStartState state = new DayStartState();
            state.Bind(run, () => started = true);

            Assert.IsTrue(state.PressStart());
            Assert.IsTrue(started);
            Assert.IsFalse(state.IsOpen);
            Assert.AreEqual(RunPhase.InDay, run.Phase);
            Assert.AreEqual(credits - balance.upkeep, run.Credits);
            Assert.AreEqual(1, DockedCount(run));
            Assert.IsFalse(state.PressStart());
        }

        [Test]
        public void ScreenOpensAgainForTheNextDay()
        {
            Run run = NewRun();
            DayStartState state = new DayStartState();
            state.Bind(run, null);
            state.PressStart();
            FinishDay(run);
            Assert.AreEqual(RunPhase.DayEnded, run.Phase);

            Assert.IsFalse(state.IsOpen);
            Assert.IsTrue(run.Continue().Success);
            int credits = run.Credits;
            state.Open();

            Assert.IsTrue(state.IsOpen);
            Assert.AreEqual(2, state.Day);
            Assert.AreEqual("Day 2", state.TitleText(content).Replace("Day 2", "Day 2"));
            Assert.AreEqual("Brief two", state.BriefText(content));
            Assert.AreEqual(credits, run.Credits);
            Assert.AreEqual(0, DockedCount(run));

            Assert.IsTrue(state.PressStart());
            Assert.AreEqual(RunPhase.InDay, run.Phase);
            Assert.AreEqual(credits - balance.upkeep, run.Credits);
        }

        [Test]
        public void ScreenOpensAgainAfterPlayAgain()
        {
            DayStartState state = new DayStartState();
            Run first = NewRun();
            state.Bind(first, null);
            state.PressStart();
            Assert.IsFalse(state.IsOpen);

            Run second = NewRun();
            state.Bind(second, null);

            Assert.IsTrue(state.IsOpen);
            Assert.AreEqual(1, state.Day);
            Assert.AreEqual(RunPhase.BeforeDay, second.Phase);
            Assert.AreEqual(0, DockedCount(second));
        }

        [Test]
        public void OpenDoesNothingWhileADayIsPlayed()
        {
            Run run = NewRun();
            DayStartState state = new DayStartState();
            state.Bind(run, null);
            state.PressStart();

            state.Open();

            Assert.IsFalse(state.IsOpen);
        }
    }
}

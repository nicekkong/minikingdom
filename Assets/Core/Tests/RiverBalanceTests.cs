namespace MiniKingdom.Core.Tests
{
    public class RiverBalanceTests : MapBalanceTests
    {
        protected override MapInfo Map => MapCatalog.Find(RiverBridge.Id);
        protected override BotOrder[] Reference => BalanceBuilds.River;
        protected override BotOrder[] OneMine => BalanceBuilds.RiverOneMine;
        protected override BotOrder[] ThreeMines => BalanceBuilds.RiverThreeMines;
        protected override BotOrder[] Archers(string layout) => BalanceBuilds.RiverArchers(layout);
        protected override int FirstShieldWave => 4;
        protected override int FirstMageWave => 8;
        protected override (int Waiting, int Early) ReferenceLives => (8, 5);
        protected override int ArcherLivesAtMost => 3;
        protected override bool SearchedOrdersRunOut => true;
    }
}

// What Client/HdMaps2048.cs needs to know from the app: the figure standing on the hero page (or null).
namespace Sigilbound.Client
{
    public sealed partial class App
    {
        public CharacterView HeroPageView => Screen == ScreenId.Hero && _lineup.Count == 1 && _lineup[0] ? _lineup[0] : null;
    }
}

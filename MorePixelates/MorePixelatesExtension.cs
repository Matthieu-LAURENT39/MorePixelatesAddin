using Pinta.Core;

namespace MorePixelates
{
    [Mono.Addins.Extension]
    public class MorePixelatesExtension : IExtension
    {
        public void Initialize()
        {
            PintaCore.Effects.RegisterEffect(new HexagonPixelateEffect(PintaCore.Services));
        }

        public void Uninitialize()
        {
            PintaCore.Effects.UnregisterInstanceOfEffect(typeof(HexagonPixelateEffect));
        }
    }
}
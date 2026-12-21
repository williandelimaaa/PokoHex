using System.Collections.Generic;
using PokoHex.Core;

namespace PokoHex;

/// <summary>
/// The Portuguese names of outfits and hairstyles, copied from the game's own Portuguese text (the same spelling the translation uses).
/// They are looked up by item number because short English names ("Red", "Cool") would clash with other words in the program.
/// The outfits and hairstyles that only exist in newer game versions have no Portuguese name yet and keep the English one.
/// </summary>
public static class WardrobeNames
{
    private static readonly Dictionary<int, string> Pt = new()
    {
        [2400] = "Traje da Equipe Rocket", [2401] = "Traje rochoso", [2402] = "Traje de patrulheiro", [2403] = "Traje de ninja",
        [2404] = "Traje de Mestre Psíquico", [2405] = "Traje de Faixa-Preta", [2406] = "Traje de marinheiro", [2407] = "Traje de supernerd",
        [2408] = "Traje de valentão", [2409] = "Traje de criador de aves", [2410] = "Traje vermelho", [2411] = "Traje renovado",
        [2412] = "Traje descolado", [2413] = "Traje de travessuras", [2414] = "Traje aconchegante", [2415] = "Traje esportivo",
        [2416] = "Traje chique", [2417] = "Traje de professor", [2418] = "Traje de turista", [2419] = "Traje de sereia",
        [2420] = "Traje de criança", [2421] = "Traje radical", [2422] = "Traje alegre", [2423] = "Traje de triatleta",
        [2460] = "Cacheado", [2461] = "Repartido", [2462] = "Volumoso", [2463] = "Sereia",
        [2464] = "Maria-chiquinha com pontas viradas para cima", [2465] = "Franja lateral", [2466] = "Simples", [2467] = "Franja longa",
        [2468] = "Longo", [2469] = "Com topete", [2470] = "Rabo de cavalo", [2471] = "Curto e despenteado", [2472] = "Rabos laterais",
    };

    /// <summary>The name to show for an outfit or hairstyle, in the interface language.</summary>
    public static string Of(WardrobeEntry entry) => Loc.Portuguese && Pt.TryGetValue(entry.Id, out var name) ? name : Loc.T(entry.Name);
}

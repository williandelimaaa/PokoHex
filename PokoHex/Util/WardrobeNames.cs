using System.Collections.Generic;
using PokoHex.Core;

namespace PokoHex;

/// <summary>
/// The Portuguese names of outfits and hairstyles, copied from the game's own Portuguese text (the same spelling the translation uses).
/// They are looked up by item number because short English names ("Red", "Cool") would clash with other words in the program.
/// </summary>
public static class WardrobeNames
{
    private static readonly Dictionary<int, string> Pt = new()
    {
        [2400] = "Traje do Centro Pokémon",
        [2401] = "Traje da Equipe Rocket",
        [2402] = "Traje rochoso",
        [2403] = "Traje de patrulheiro",
        [2404] = "Traje de ninja",
        [2405] = "Traje de Mestre Psíquico",
        [2406] = "Traje de Faixa-Preta",
        [2407] = "Traje de marinheiro",
        [2408] = "Traje de supernerd",
        [2409] = "Traje de valentão",
        [2410] = "Traje de criador de aves",
        [2411] = "Traje vermelho",
        [2412] = "Traje renovado",
        [2413] = "Traje descolado",
        [2414] = "Traje de travessuras",
        [2415] = "Traje aconchegante",
        [2416] = "Traje esportivo",
        [2417] = "Traje chique",
        [2418] = "Traje de professor",
        [2419] = "Traje de turista",
        [2420] = "Traje de sereia",
        [2421] = "Traje de criança",
        [2422] = "Traje radical",
        [2423] = "Traje alegre",
        [2424] = "Traje de triatleta",
        [2425] = "Traje tranquilo",
        [2426] = "Traje sereno",
        [2427] = "Traje elegante",
        [2428] = "Traje de luta",
        [2429] = "Traje de entrevista",
        [2460] = "Cacheado",
        [2461] = "Repartido",
        [2462] = "Volumoso",
        [2463] = "Sereia",
        [2464] = "Maria-chiquinha com pontas viradas para cima",
        [2465] = "Franja lateral",
        [2466] = "Simples",
        [2467] = "Franja longa",
        [2468] = "Longo",
        [2469] = "Com topete",
        [2470] = "Rabo de cavalo",
        [2471] = "Curto e despenteado",
        [2472] = "Rabos laterais",
        [2473] = "Chanel com franja reta",
        [2474] = "Rabo de cavalo lateral",
        [2475] = "Marias-chiquinhas semipresas",
        [2476] = "Marias-chiquinhas com as laterais raspadas",
    };


    /// <summary>The name to show for an outfit or hairstyle, in the interface language.</summary>
    public static string Of(WardrobeEntry entry) => Loc.Portuguese && Pt.TryGetValue(entry.Id, out var name) ? name : Loc.T(entry.Name);
}

<p align="center">
  <img src="docs/images/logo.png" alt="PokoHex" width="560">
</p>

<p align="center">
  <img alt="License" src="https://img.shields.io/badge/License-GPLv3-blue.svg">
</p>

<p align="center">
  <a href="#-português-brasil">🇧🇷 Português</a> ·
  <a href="#-english">🇺🇸 English</a> ·
  <a href="#capturas-de-tela--screenshots">🖼️ Capturas de tela / Screenshots</a>
</p>

---

## 🇧🇷 Português (Brasil)

> [!NOTE]
> **Este é um fork modificado** do [berichan/PokoHex](https://github.com/berichan/PokoHex) (GPL-3.0), feito por Willian de Lima com a ajuda de inteligência artificial (Claude, da Anthropic).
> Programa original e créditos: **berichan**. Os links de builds do projeto original apontam para o projeto original, não para este fork.

Editor de saves do **Pokopia** (Poko a Pokémon). Edita saves extraídos (dump) do Nintendo Switch 2.

* Use o seu próprio save: este programa **não** extrai o save do seu console.

**Versão atual: v1.4.0** (veja a página de [Releases](https://github.com/williandelimaaa/PokoHex-Enhanced/releases)).

### O que este fork adiciona

* Copiar, colar e duplicar itens, arrastar e soltar slots, edição em lote (seleção com o mouse, menu de contexto e atalhos de teclado)
* Aba **Armazenamento**: edite as caixas de armazenamento grandes slot por slot, preencha por categoria oficial e edite a pintura (cor/padrão)
* Exportar no mesmo lugar com backup automático do save inteiro (B00, G00 e S00) e comparação com o save original antes de exportar
* Barra única de busca de itens: busca aproximada, por número, em vários idiomas ao mesmo tempo, por categoria e por grupo de "Favorito dos Pokémon", com lista de resultados agrupada
* Ficha do item com a descrição oficial, a categoria e os grupos de favoritos dos Pokémon
* Interface em português do Brasil e nomes/descrições de itens em português ("Português Brasileiro" como 10º idioma de itens)
* **Aba Favoritos (v1.1.0):** escolha um Pokémon (normal, Event ou Bubbly), veja os itens que ele gosta (os 6 favoritos) e envie os que quiser para a bolsa ou para uma caixa de armazenamento, com desfazer. Na v1.2.0 também dá para ordenar (A a Z, número da Pokédex), mostrar só os moradores que você já tem e copiar itens (Ctrl+C ou botão direito) para colar na Bolsa/Armazenamento
* **Novidades da v1.2.0:** cartão do jogador (nome, tempo de jogo, último save, renomear), atalhos (amizade máxima, 99 de cada item, todos os emotes, todas as roupas e cabelos), Roda de Habilidades de verdade (clique e arraste), Roupas e cabelos (em duas caixas) e Coleções, paleta de cores só com ícones (com a opção "todas as cores"; só aparecem as cores que o item tem), seleção de vários itens com Shift + arrastar, painel de ações em lote (cor, quantidade, copiar, recortar, duplicar, limpar e mandar para a bolsa ou o armazenamento), abrir direto o último save, nomes e grupos de 78 flags com grau de certeza, Missões (experimental), gerenciador de backups e data de chegada dos moradores
* **Novidades da v1.3.0:** abre e salva saves do **3.0.0 (Dazzling Decorations)**, além dos 2.0.x (o que só existe no 3.0.0 fica escondido enquanto um save 2.0.x está aberto); 334 itens novos, 20 habitats novos, moradores, emotes, poses e molduras de foto, receitas, Registros Humanos, Artefatos Antigos, roupas e cabelos do 3.0.0; peças de ilha do 3.0.0 no Mapa; **acessórios dos moradores (experimental)** com copiar, colar e remover em vários moradores de uma vez e o que cada um veste mostrado no quadradinho; busca de itens por **origem** (jogo base, Evento, Bubbly Basin, Dazzling Decorations); imagens dos itens de evento; sementes mostradas com a planta e uma folhinha; paleta de tintas reorganizada
* **Novidades da v1.4.0:** nova aba **Biblioteca** (logo depois de Armazenamento): todos os itens do jogo em forma de catálogo com imagem e nome, com busca e **filtros bem precisos** (categoria, parte da construção, material, cor, estilo/conjunto, cômodo, função, peça, forma, natureza, série, Pokémon, pintura, favorito de Pokémon, origem e "Meu save": o que falta registrar, o que está na bolsa ou no armazenamento), versões (cores/tamanhos) juntas em uma só imagem, ordenação, envio para a bolsa ou o armazenamento com desfazer, copiar para colar em outra aba e uma **cesta** para juntar itens de vários filtros e enviar tudo de uma vez; itens internos (presentes, troféus, anotações) e sem imagem ficam escondidos, com opção de mostrar
* Visual claro (Windows) e escuro, escolhido no menu Tema; abas grandes e do mesmo tamanho; tela de abertura cujo contorno do hexágono se enche como uma barra de carregamento (pode ser desligada no menu Tema)

### Como baixar e usar (Windows)

1. Baixe o `PokoHex-win-x64.zip` na página de [Releases deste fork](https://github.com/williandelimaaa/PokoHex-Enhanced/releases).
2. Extraia o zip numa pasta.
3. Abra o `PokoHex.exe`.

As builds do programa original ficam nos [Releases originais](https://github.com/berichan/PokoHex/releases). Para qualquer plataforma/navegador, existe a versão web: [PokoHex.Web](https://berichan.github.io/PokoHex/).

### Conteúdo de terceiros incluído

* Textos em português (Brasil) e descrições de itens/nomes de grupos de favoritos em todos os idiomas: tradução de fã **"Pokémon Pokopia PT-BR", de LucianoNeo** (https://github.com/LucianoNeo/pokemon-pokopia-pt-br, Rev. 3.0.0).
* Descrições de itens em inglês, listas de Favoritos dos Pokémon por item, os 6 favoritos de cada Pokémon, categorias, as listas de itens de Evento/Bubbly Basin e as imagens de itens e habitats: lidos do [PokopiaDex](https://pokopiadex.com/items). Imagens de menu: Bulbagarden Archives.
* Nomes de flags, lista de missões, Registros Humanos, Artefatos Antigos, roupas/cabelos e as imagens de roupas/cabelos, o formato do save 3.0.0 e o lugar onde ficam os acessórios dos moradores: do projeto [Pokopia-Editor](https://github.com/cycalo/Pokopia-Editor), de **cycalo** (GPL-3.0). Nomes das missões: **MrGrangerplays**. Pesquisa inicial do save: **cippy-9**.
* Os textos do jogo pertencem à Nintendo / Creatures Inc. / GAME FREAK inc. Este projeto não é oficial e não tem ligação com elas.
* Se você é dono de algum desses conteúdos e quer que seja removido ou creditado de outra forma, abra uma issue que isso será resolvido.

Veja o arquivo `CREDITOS-TRADUCAO.txt` para mais detalhes.

> [!WARNING]
> **Sempre faça backup** do save do seu console e das suas edições antes de editar ou restaurar qualquer arquivo de save!
>
> **Acessórios dos moradores são experimentais:** o lugar do save onde isso fica não foi totalmente testado no jogo, e alguns acessórios podem não se encaixar em todos os Pokémon.
>
> **Não apoiamos nem aceitamos trapaça que prejudique outras pessoas.** Seja responsável!

---

## 🇺🇸 English

> [!NOTE]
> **This is a modified fork** of [berichan/PokoHex](https://github.com/berichan/PokoHex) (GPL-3.0), modified by Willian de Lima with the help of artificial intelligence (Claude, by Anthropic).
> Original program and credit: **berichan**. The original builds/links point to the original project, not to this fork.

Save editor for **Pokopia** (Poko a Pokémon). Edits savedata dumped from the Nintendo Switch 2.

* Bring your own save file data; this program does not dump it from your console.

**Current version: v1.4.0** (see the [Releases](https://github.com/williandelimaaa/PokoHex-Enhanced/releases) page).

### What this fork adds

* Copy / paste / duplicate items, drag & drop of slots, batch editing (mouse selection, context menu, keyboard shortcuts)
* **Storage** tab: edit big storage boxes slot by slot, fill by official category, paint (color/pattern) editing
* Export in place with an automatic backup of the whole save (B00, G00 and S00), and comparison with the original save before exporting
* Single item search bar: fuzzy search, by number, in several languages at once, by category and by "Pokémon Favorite" group, with a grouped result list
* Item card with the official description, category and Pokémon Favorite groups
* Brazilian Portuguese interface and item names/descriptions ("Português Brasileiro" as a 10th item language)
* **Favorites tab (v1.1.0):** pick a Pokémon (normal, Event or Bubbly), see the items it likes (its 6 favorites) and send the ones you choose to the bag or to a storage box, with undo. In v1.2.0 you can also sort (A to Z, Pokédex number), show only the residents you already have, and copy items (Ctrl+C or right-click) to paste in Items/Storage
* **New in v1.2.0:** player card (name, play time, last saved, rename), shortcuts (max friendship, 99 of every item, all emotes, all outfits and hairstyles), a real Skill Wheel (click and drag), Outfits and hair (in two boxes) and Collections, an icon-only color palette (with an "all colors" option; only the colors an item has are shown), multi-select with Shift + drag, a batch panel (color, amount, copy, cut, duplicate, clear and send to the bag or storage), open the last save on start, names and groups for 78 flags with a certainty level, Quests (experimental), a backup manager and the date each resident arrived
* **New in v1.3.0:** opens and saves **3.0.0 (Dazzling Decorations)** saves besides 2.0.x (anything that only exists in 3.0.0 stays hidden while a 2.0.x save is open); 334 new items, 20 new habitats, residents, emotes, photo poses and frames, recipes, Human Records, Ancient Artifacts, outfits and hairstyles of 3.0.0; 3.0.0 island parts in the Map; resident **accessories (experimental)** with copy, paste and remove for several residents at once and what each one wears shown on its tile; item search by **origin** (base game, Event, Bubbly Basin, Dazzling Decorations); pictures for event items; seeds shown with their plant and a small leaf; a tidier paint palette
* **New in v1.4.0:** new **Library** tab (right after Storage): every item of the game as a catalog with pictures and names, with search and **very precise filters** (category, part of the building, material, color, style/set, room, function, piece, shape, nature, series, Pokémon, paint, Pokémon favorite, origin and "My save": what is not registered yet, what is in the bag or storage), versions (colors/sizes) grouped in one picture, sorting, sending to the bag or storage with undo, copy to paste in another tab and a **basket** to collect items from many filters and send everything at once; internal items (gifts, trophies, notes) and items without a picture are hidden, with an option to show them
* Light (Windows) and dark look, chosen in the Theme menu; big tabs of the same size; an opening screen whose hexagon outline fills like a loading bar (can be turned off in the Theme menu)

### Download and use (Windows)

1. Download `PokoHex-win-x64.zip` from the [Releases of this fork](https://github.com/williandelimaaa/PokoHex-Enhanced/releases).
2. Extract the zip into a folder.
3. Run `PokoHex.exe`.

The original program's builds are in the [original Releases](https://github.com/berichan/PokoHex/releases). For any platform/browser, there is the web version: [PokoHex.Web](https://berichan.github.io/PokoHex/).

### Third-party content included

* Portuguese (Brazil) texts and the item descriptions/favorite-group names in all languages: fan translation **"Pokémon Pokopia PT-BR" by LucianoNeo** (https://github.com/LucianoNeo/pokemon-pokopia-pt-br, Rev. 3.0.0).
* English item descriptions, Pokémon Favorite lists per item, the 6 favorites of each Pokémon, categories, the Event/Bubbly Basin item lists and the item and habitat pictures: read from [PokopiaDex](https://pokopiadex.com/items). Menu pictures: Bulbagarden Archives.
* Flag names, quest list, Human Records, Ancient Artifacts, outfits/hairstyles and their pictures, the 3.0.0 save layout and where resident accessories are kept: from the [Pokopia-Editor](https://github.com/cycalo/Pokopia-Editor) project by **cycalo** (GPL-3.0). Quest names: **MrGrangerplays**. Early save research: **cippy-9**.
* Game text belongs to Nintendo / Creatures Inc. / GAME FREAK inc. This project is unofficial and not affiliated with them.
* If you are the owner of any of this content and want it removed or credited differently, please open an issue and it will be handled.

See `CREDITOS-TRADUCAO.txt` for details.

> [!WARNING]
> **Always keep save backups** of your save from your console and edits before editing or restoring any savefiles!
>
> **Resident accessories are experimental:** where they are kept in the save has not been fully tested in the game, and some accessories may not fit every Pokémon.
>
> **We do not support or condone cheating at the expense of others.** Please be responsible!

---

## Capturas de tela / Screenshots

Na ordem das abas do programa. / In the order of the tabs of the app.

**Jogador / Player**

<img src="docs/images/01-jogador.png" alt="Jogador / Player" width="820">

**Bolsa / Bag**

<img src="docs/images/02-bolsa.png" alt="Bolsa / Bag" width="820">

**Armazenamento / Storage**

<img src="docs/images/03-armazenamento.png" alt="Armazenamento / Storage" width="820">

**Favoritos / Favorites**

<img src="docs/images/04-favoritos.png" alt="Favoritos / Favorites" width="820">

**Moradores / Villagers**

<img src="docs/images/05-moradores.png" alt="Moradores / Villagers" width="820">

**Catálogo / Catalogue**

<img src="docs/images/06-catalogo.png" alt="Catálogo / Catalogue" width="820">

**Pontos de foto / Photo spots**

<img src="docs/images/07-pontos-de-foto.png" alt="Pontos de foto / Photo spots" width="820">

**Mapa / Map**

<img src="docs/images/08-mapa.png" alt="Mapa / Map" width="820">

**Flags**

<img src="docs/images/09-flags.png" alt="Flags" width="820">

---

Baseado no estilo do [NHSE](https://github.com/kwsch/NHSE). / Based on the style of [NHSE](https://github.com/kwsch/NHSE).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PokoHex;

/// <summary>
/// Language of the program's own texts (menus, buttons, messages).
/// It never touches item, villager or other game names, those come from the game files.
/// The English text is the key, so anything missing from the table simply stays in English.
/// </summary>
public static class Loc
{
    private sealed class Applied(string english)
    {
        public readonly string English = english;
        public string Current = english;
    }

    private static readonly Dictionary<object, Applied> Seen = new(ReferenceEqualityComparer.Instance);

    public static bool Portuguese { get; private set; }

    public static string T(string english) => Portuguese && Pt.TryGetValue(english, out var text) ? text : english;

    /// <summary>Translates a message that came from inside the program (a save error, for example).</summary>
    public static string Msg(string message)
    {
        if (!Portuguese)
            return message;
        if (Pt.TryGetValue(message, out var text))
            return text;
        var match = Regex.Match(message, @"^Only (\d+) big storage box records are available\.$");
        if (match.Success)
            return $"Só existem {match.Groups[1].Value} registros de big storage box disponíveis.";
        match = Regex.Match(message, @"^The name must fit in (\d+) UTF-8 bytes\.$");
        if (match.Success)
            return $"O nome deve caber em {match.Groups[1].Value} bytes UTF-8.";
        return message;
    }

    public static string F(string english, params object[] args) => string.Format(CultureInfo.CurrentCulture, T(english), args);

    private static string SettingPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PokoHex", "interface-language.txt");

    /// <summary>Reads the saved choice. On the first run it follows the Windows language.</summary>
    public static void LoadSetting()
    {
        try
        {
            if (File.Exists(SettingPath))
            {
                Portuguese = File.ReadAllText(SettingPath).Trim().Equals("pt-BR", StringComparison.OrdinalIgnoreCase);
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Portuguese = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt";
    }

    public static void SaveSetting()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingPath)!);
            File.WriteAllText(SettingPath, Portuguese ? "pt-BR" : "en");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public static void Set(bool portuguese) => Portuguese = portuguese;

    private static void Translate(object key, string current, Action<string> set)
    {
        if (!Seen.TryGetValue(key, out var applied))
        {
            if (!Pt.ContainsKey(current))
                return;
            applied = new Applied(current);
            Seen[key] = applied;
        }
        // The program changed this text since last time (a status line, for example): leave it alone.
        if (current != applied.Current)
            return;
        var target = T(applied.English);
        if (target != current)
            set(target);
        applied.Current = target;
    }

    /// <summary>Translates every label, button, tab, group, column header and menu item below the control.</summary>
    public static void Apply(Control root)
    {
        if (root is Label or ButtonBase or GroupBox or TabPage)
            Translate(root, root.Text, text => root.Text = text);
        if (root is DataGridView grid)
        {
            foreach (DataGridViewColumn column in grid.Columns)
                Translate(column, column.HeaderText, text => column.HeaderText = text);
        }
        if (root is ToolStrip strip)
            Apply(strip);
        foreach (Control child in root.Controls)
            Apply(child);
    }

    public static void Apply(ToolStrip strip) => Apply(strip.Items);

    private static void Apply(ToolStripItemCollection items)
    {
        foreach (ToolStripItem item in items)
        {
            if (item is ToolStripMenuItem or ToolStripLabel)
                Translate(item, item.Text, text => item.Text = text);
            if (item is ToolStripDropDownItem { HasDropDownItems: true } drop)
                Apply(drop.DropDownItems);
        }
    }

    private static readonly Dictionary<string, string> Pt = new()
    {
        // Main window
        ["&File"] = "&Arquivo",
        ["Items:"] = "Itens:",
        ["Interface:"] = "Interface:",
        ["&Open save folder..."] = "&Abrir pasta do save...",
        ["&Export save copy..."] = "&Exportar cópia do save...",
        ["E&xit"] = "&Sair",
        ["&Credits..."] = "&Créditos...",
        ["Credits"] = "Créditos",
        ["PokoHex - modified version (fork)"] = "PokoHex - versão modificada (fork)",
        ["Modifications by Willian de Lima, with the help of artificial intelligence (Claude, by Anthropic)."] = "Modificações feitas por Willian de Lima, com ajuda de inteligência artificial (Claude, da Anthropic).",
        ["This program is a modification (fork) of PokoHex by berichan:"] = "Este programa é uma modificação (fork) do PokoHex, de berichan:",
        ["Portuguese (Brazil) item and text names: fan translation by LucianoNeo:"] = "Nomes e textos em português (Brasil): tradução de fã feita por LucianoNeo:",
        ["Pokopia is a game by Nintendo / Game Freak / Koei Tecmo / The Pokémon Company. This is an unofficial tool."] = "Pokopia é um jogo da Nintendo / Game Freak / Koei Tecmo / The Pokémon Company. Esta é uma ferramenta não oficial.",
        ["Open a save folder to begin."] = "Abra uma pasta de save para começar.",
        ["Player"] = "Jogador",
        ["Items"] = "Bolsa",
        ["Villagers"] = "Moradores",
        ["Map"] = "Mapa",
        ["Flags"] = "Flags",
        ["Photo Ops"] = "Pontos de foto",
        ["Catalogue"] = "Catálogo",
        ["Storage"] = "Armazenamento",
        ["Skills"] = "Habilidades",
        ["Reactions"] = "Reações",
        ["Player name:"] = "Nome do jogador:",
        ["Life Coins:"] = "Life Coins:",
        ["Slot"] = "Slot",
        ["Item"] = "Item",
        ["Amount"] = "Quantidade",
        ["Paint"] = "Pintura",
        ["Inventory:"] = "Bolsa:",
        ["Main inventory"] = "Bolsa principal",
        ["Secondary bar"] = "Bolsa secundária",
        ["Item:"] = "Item:",
        ["Amount:"] = "Quantidade:",
        ["Set"] = "Aplicar",
        ["Clear"] = "Limpar",
        ["Copy"] = "Copiar",
        ["Paste"] = "Colar",
        ["Duplicate"] = "Duplicar",
        ["Item catalog"] = "Catálogo de itens",
        ["Type an item name to search.\r\n\r\nSet applies the selected item and amount.\r\nZero clears the slot.\r\n\r\nSelect several slots by dragging the mouse, or with Shift and Ctrl.\r\nCopy remembers the selected slots (item, amount, colors and pattern).\r\nPaste writes them starting at the first selected slot, in either bar.\r\nDuplicate puts copies in the next empty slots of this bar.\r\n\r\nRight-click opens a menu with all of this.\r\nShortcuts: Ctrl+C copy, Ctrl+X cut, Ctrl+V paste,\r\nCtrl+D duplicate, Del clear, Ctrl+Z undo, Ctrl+A select all.\r\n\r\nExport saves your changes to a new folder."]
            = "Digite o nome de um item para buscar.\r\n\r\nAplicar grava o item e a quantidade escolhidos.\r\nQuantidade zero limpa o slot.\r\n\r\nSelecione vários slots arrastando o mouse, ou com Shift e Ctrl.\r\nCopiar guarda os slots selecionados (item, quantidade, cores e padrão).\r\nColar escreve a partir do primeiro slot selecionado, nas duas barras.\r\nDuplicar põe cópias nos próximos slots vazios desta barra.\r\n\r\nBotão direito: menu com tudo isso.\r\nAtalhos: Ctrl+C copiar, Ctrl+X recortar, Ctrl+V colar,\r\nCtrl+D duplicar, Del limpar, Ctrl+Z desfazer, Ctrl+A selecionar tudo.\r\n\r\nExportar salva suas mudanças em uma nova pasta.",

        // Batch editing menu (bag and storage)
        ["Cut"] = "Recortar",
        ["Paste into empty slots"] = "Colar nos slots vazios",
        ["Clear selected"] = "Limpar selecionados",
        ["Delete"] = "Excluir",
        ["Select all"] = "Selecionar tudo",
        ["Undo"] = "Desfazer",
        ["Redo"] = "Refazer",
        ["Slot(s)"] = "Slot(s)",

        // Storage tab
        ["Scan map"] = "Ler mapa",
        ["Edit slots"] = "Editar slots",
        ["Fill by category"] = "Preencher por categoria",
        ["Box number:"] = "Número da caixa:",
        ["Clear slot"] = "Limpar slot",
        ["Bag to slot"] = "Bolsa para slot",
        ["Slot to bag"] = "Slot para bolsa",
        ["Empty this box"] = "Esvaziar esta caixa",
        ["First box to fill:"] = "Primeira caixa a preencher:",
        ["How many boxes to fill:"] = "Quantas caixas preencher:",
        ["Amount per item:"] = "Quantidade por item:",
        ["Fill boxes"] = "Preencher caixas",
        ["Empty boxes"] = "Esvaziar caixas",
        ["Bag slot (1-130):"] = "Slot da bolsa (1-130):",

        // Ability editor
        ["Move"] = "Golpe",
        ["Learned"] = "Aprendido",
        ["Uses"] = "Usos",
        ["Learn"] = "Aprender",
        ["Learn all"] = "Aprender todos",
        ["Unlock Dive"] = "Desbloquear Mergulho",
        ["Unlock food boost"] = "Desbloquear bônus de comida",
        ["Unlock absorption"] = "Desbloquear absorção",
        ["Skill wheel order"] = "Ordem da roda de habilidades",

        // Catalogue, flags, photos, villagers
        ["View:"] = "Ver:",
        ["Search:"] = "Buscar:",
        ["ID"] = "ID",
        ["Name"] = "Nome",
        ["Status"] = "Situação",
        ["Known only"] = "Somente conhecidas",
        ["Enabled"] = "Ativada",
        ["Warning: Flags may affect gameplay progression, toggle these at your own risk."] = "Aviso: as flags podem afetar a progressão do jogo. Altere por sua conta e risco.",
        ["Completed"] = "Concluído",
        ["Photos"] = "Fotos",
        ["Photo Op"] = "Ponto de foto",
        ["Reset"] = "Redefinir",
        ["Export photo…"] = "Exportar foto…",
        ["Photo:"] = "Foto:",
        ["Villager"] = "Morador",
        ["Friendship points:"] = "Pontos de amizade:",
        ["Name conversation completed"] = "Conversa de nome concluída",
        ["Home:"] = "Casa:",
        ["Color 1"] = "Cor 1",
        ["Color 2"] = "Cor 2",
        ["Color 3"] = "Cor 3",
        ["Pattern"] = "Padrão",
        ["Gallery"] = "Galeria",

        // Map editor
        ["Area:"] = "Área:",
        ["Region:"] = "Região:",
        ["Layer Y:"] = "Camada Y:",
        ["Show all heights"] = "Mostrar todas as alturas",
        ["Interior:"] = "Interior:",
        ["Interiors"] = "Interiores",
        ["Only visible objects"] = "Somente objetos visíveis",
        ["Placement"] = "Posicionamento",
        ["Replacement (part variation):"] = "Substituição (variação da peça):",
        ["Direction:"] = "Direção:",
        ["Click to select. Right-click to position. Set applies changes."] = "Clique para selecionar. Botão direito para posicionar. Aplicar confirma as mudanças.",

        // Messages
        ["Select the save folder containing your G00 and S00 folders"] = "Selecione a pasta do save, que contém as pastas G00 e S00",
        ["Select a new, empty folder for the edited save"] = "Selecione uma pasta nova e vazia para o save editado",
        ["(Empty)"] = "(Vazio)",
        ["Select an item from the list."] = "Escolha um item da lista.",
        ["Slot {0} of {1}"] = "Slot {0} de {1}",
        ["Secondary bar slot {0} of {1}"] = "Slot {0} de {1} da bolsa secundária",
        ["Box {0}, slot {1} of {2}"] = "Caixa {0}, slot {1} de {2}",
        ["{0:N0} items are available"] = "{0:N0} itens disponíveis",
        ["Loaded: {0}."] = "Aberto: {0}.",
        ["Exported to {0}"] = "Exportado para {0}",
        ["The edited save was exported and verified."] = "O save editado foi exportado e verificado.",
        ["Discard changes to the opened save?"] = "Descartar as mudanças do save aberto?",
        ["Nothing to copy, the selected slots are empty."] = "Nada para copiar, os slots selecionados estão vazios.",
        ["Nothing to duplicate, the selected slots are empty."] = "Nada para duplicar, os slots selecionados estão vazios.",
        ["Nothing to paste. Copy or cut some slots first."] = "Nada para colar. Copie ou recorte alguns slots antes.",
        ["Copied {0} slot(s)."] = "{0} slot(s) copiado(s).",
        ["Cut {0} slot(s)."] = "{0} slot(s) recortado(s).",
        ["Pasted {0} slot(s) starting at slot {1}."] = "{0} slot(s) colado(s) a partir do slot {1}.",
        ["Duplicated {0} slot(s)."] = "{0} slot(s) duplicado(s).",
        ["Cleared {0} slot(s)."] = "{0} slot(s) limpo(s).",
        ["Undone: {0} slot(s) restored."] = "Desfeito: {0} slot(s) restaurado(s).",
        ["The Map tab has a change that cannot be applied:\r\n\r\n{0}\r\n\r\nExport without that change?"] = "A aba Mapa tem uma mudança que não pode ser aplicada:\r\n\r\n{0}\r\n\r\nExportar sem essa mudança?",
        ["Nothing to undo."] = "Nada para desfazer.",
        ["It does not fit: the group needs {0} slots from slot {1}, but this one ends at slot {2}. Nothing was pasted."]
            = "Não cabe: o grupo precisa de {0} slots a partir do slot {1}, mas aqui termina no slot {2}. Nada foi colado.",
        ["There are not enough empty slots: {0} needed, {1} free. Nothing was changed."]
            = "Não há slots vazios suficientes: {0} necessários, {1} livres. Nada foi alterado.",
        ["Set {0} x{1} in {2} slot(s)."] = "{0} x{1} aplicado em {2} slot(s).",
        ["Slot emptied."] = "Slot esvaziado.",
        ["That bag slot is empty."] = "Esse slot da bolsa está vazio.",
        ["This slot is empty, nothing to copy."] = "Este slot está vazio, nada para copiar.",
        ["Copied {0} x{1} from bag slot {2} into slot {3}."] = "{0} x{1} copiado do slot {2} da bolsa para o slot {3}.",
        ["Copied slot {0} into bag slot {1}."] = "Slot {0} copiado para o slot {1} da bolsa.",
        ["Box {0} emptied."] = "Caixa {0} esvaziada.",
        ["This empties all {0} slots of box {1}.\r\n\r\nContinue?"] = "Isso esvazia todos os {0} slots da caixa {1}.\r\n\r\nContinuar?",
        ["Press Scan map to read the big storage boxes of this save."] = "Clique em Ler mapa para ler as big storage boxes deste save.",
        ["Open a save and press Scan map to read the big storage boxes."] = "Abra um save e clique em Ler mapa para ler as big storage boxes.",
        ["none"] = "nenhuma",
        ["Big storage boxes placed on the map: {0}. Box numbers that hold items: {1}.\r\nEach box you place gets the next free number, so box {2} is the next one you place.\r\nAll {3} items need {4} boxes of {5} slots."]
            = "Big storage boxes colocadas no mapa: {0}. Números de caixa que têm itens: {1}.\r\nCada caixa que você colocar recebe o próximo número livre, então a próxima será a caixa {2}.\r\nTodos os {3} itens precisam de {4} caixas de {5} slots.",
        ["The last box would be number {0}, but only {1} are available."] = "A última caixa seria a número {0}, mas só existem {1}.",
        ["This replaces everything inside big storage box numbers {0} to {1} with {2} item stacks of {3}.\r\n\r\nContinue?"]
            = "Isso substitui tudo que está nas big storage boxes de número {0} a {1} por {2} pilhas de itens de {3}.\r\n\r\nContinuar?",
        ["This empties big storage boxes {0} to {1}.\r\n\r\nContinue?"] = "Isso esvazia as big storage boxes {0} a {1}.\r\n\r\nContinuar?",
        ["Filled boxes {0} to {1} with {2} items. {3} items did not fit. Use File > Export save copy."]
            = "Caixas {0} a {1} preenchidas com {2} itens. {3} itens não couberam. Use Arquivo > Exportar cópia do save.",
        ["Filled boxes {0} to {1} with all {2} items. Use File > Export save copy, then place {3} big storage boxes in the game."]
            = "Caixas {0} a {1} preenchidas com todos os {2} itens. Use Arquivo > Exportar cópia do save e depois coloque {3} big storage boxes no jogo.",
        ["Emptied boxes {0} to {1}. Use File > Export save copy."] = "Caixas {0} a {1} esvaziadas. Use Arquivo > Exportar cópia do save.",
        ["Select slots by dragging the mouse, or with Shift and Ctrl. Right-click for the menu. Ctrl+C copy, Ctrl+X cut, Ctrl+V paste, Ctrl+D duplicate, Del clear, Ctrl+Z undo. Bag to slot and Slot to bag copy the whole item, including its color and pattern. Use File > Export save copy when you are done."]
            = "Selecione slots arrastando o mouse, ou com Shift e Ctrl. Botão direito abre o menu. Ctrl+C copiar, Ctrl+X recortar, Ctrl+V colar, Ctrl+D duplicar, Del limpar, Ctrl+Z desfazer. Bolsa para slot e Slot para bolsa copiam o item inteiro, com cor e padrão. Use Arquivo > Exportar cópia do save quando terminar.",

        // Other editors
        ["Resident ID: {0:D4}"] = "ID do morador: {0:D4}",
        ["Thank points: {0}\r\nPresent level received: {1}\r\nWaiting for a present: {2}"] = "Pontos de agradecimento: {0}\r\nNível de presente recebido: {1}\r\nEsperando um presente: {2}",
        ["Yes"] = "Sim",
        ["No"] = "Não",
        ["Size: {0} X, {1} Y, {2} Z"] = "Tamanho: {0} X, {1} Y, {2} Z",
        ["Click to select; right-click to position. Blue: selected. Green/red: pending footprint."] = "Clique para selecionar; botão direito para posicionar. Azul: selecionado. Verde/vermelho: área pendente.",
        ["Unlocks aren’t available for this save version."] = "Os desbloqueios não estão disponíveis nesta versão do save.",
        ["Unlocked"] = "Desbloqueado",
        ["Locked"] = "Bloqueado",

        // Messages from inside the program, catalogue, photos and other editors
        ["A map part is outside the allocated map."] = "Uma peça do mapa está fora da área alocada do mapa.",
        ["A photo reference is outside the image buffer."] = "Uma referência de foto está fora do buffer de imagem.",
        ["Choose a learned reaction or leave the slot empty."] = "Escolha uma reação aprendida ou deixe o slot vazio.",
        ["Choose a learned wheel move or leave the slot empty."] = "Escolha um golpe aprendido da roda ou deixe o slot vazio.",
        ["Choose a move from the list."] = "Escolha um golpe da lista.",
        ["Choose a move with a food boost."] = "Escolha um golpe com bônus de comida.",
        ["Choose a new folder outside the opened save."] = "Escolha uma pasta nova, fora do save aberto.",
        ["Choose a reaction from the list."] = "Escolha uma reação da lista.",
        ["Enter a name without control characters."] = "Digite um nome sem caracteres de controle.",
        ["Interior furniture is view-only."] = "Os móveis de interior são somente para visualização.",
        ["Learn Rock Smash first."] = "Aprenda Rock Smash primeiro.",
        ["Learn Surf first."] = "Aprenda Surf primeiro.",
        ["Learn Water Gun first."] = "Aprenda Water Gun primeiro.",
        ["Learn the move first."] = "Aprenda o golpe primeiro.",
        ["Unlock Dive first."] = "Desbloqueie Dive primeiro.",
        ["Life Coin editing is not available."] = "A edição de Life Coins não está disponível.",
        ["Linked save files are not supported."] = "Arquivos de save vinculados (links) não são suportados.",
        ["Map editing is not available for this stage version."] = "A edição do mapa não está disponível para esta versão da fase.",
        ["None"] = "Nenhum",
        ["Photo Ops aren’t available for this save version."] = "Os Pontos de foto não estão disponíveis nesta versão do save.",
        ["Select a Photo Op."] = "Selecione um Ponto de foto.",
        ["Select a catalogue entry."] = "Selecione uma entrada do catálogo.",
        ["Select a supported color."] = "Escolha uma cor compatível.",
        ["Select a supported pattern."] = "Escolha um padrão compatível.",
        ["Select an object from this map."] = "Selecione um objeto deste mapa.",
        ["Select the save folder containing G00 and S00."] = "Selecione a pasta do save, que contém G00 e S00.",
        ["The building catalog is invalid."] = "O catálogo de construções é inválido.",
        ["The common save layout is not supported."] = "O formato do save comum não é suportado.",
        ["The compressed photo length is invalid."] = "O tamanho comprimido da foto é inválido.",
        ["The compressed save length is invalid."] = "O tamanho comprimido do save é inválido.",
        ["The compressed stage length is invalid."] = "O tamanho comprimido da fase é inválido.",
        ["The destination is occupied. Choose empty cells for the whole footprint."] = "O destino está ocupado. Escolha células vazias para toda a área do objeto.",
        ["The edited map could not be verified."] = "Não foi possível verificar o mapa editado.",
        ["The edited photos could not be verified."] = "Não foi possível verificar as fotos editadas.",
        ["The edited save could not be verified."] = "Não foi possível verificar o save editado.",
        ["The export folder must be empty."] = "A pasta de exportação precisa estar vazia.",
        ["The footprint overlaps another object. Move the other object first."] = "A área do objeto se sobrepõe a outro objeto. Mova o outro objeto primeiro.",
        ["The map allocation is invalid."] = "A alocação do mapa é inválida.",
        ["The map chunks are invalid."] = "Os blocos do mapa são inválidos.",
        ["The map part catalog is invalid."] = "O catálogo de peças do mapa é inválido.",
        ["The map part reference is invalid."] = "A referência da peça do mapa é inválida.",
        ["The map point reference is invalid."] = "A referência de ponto do mapa é inválida.",
        ["The paint catalog is invalid."] = "O catálogo de pintura é inválido.",
        ["The photo allocation is not supported."] = "A alocação de fotos não é suportada.",
        ["The photo file is missing."] = "O arquivo de fotos não foi encontrado.",
        ["The photo save layout is not supported."] = "O formato do save de fotos não é suportado.",
        ["The player name is not terminated."] = "O nome do jogador não está terminado corretamente.",
        ["The position is in an unallocated map chunk."] = "A posição está num bloco do mapa não alocado.",
        ["The position is outside the map."] = "A posição está fora do mapa.",
        ["The save contains an invalid file path."] = "O save contém um caminho de arquivo inválido.",
        ["The save contains duplicate file paths."] = "O save contém caminhos de arquivo duplicados.",
        ["The selected area is not present in this save."] = "A área selecionada não existe neste save.",
        ["The stage layout is not supported."] = "O formato da fase não é suportado.",
        ["There are more item stacks than slots in the selected boxes."] = "Há mais pilhas de itens do que slots nas caixas selecionadas.",
        ["There’s no room for more recipes in the learned order."] = "Não há espaço para mais receitas na ordem aprendida.",
        ["This is not a supported common save file."] = "Este não é um arquivo de save comum suportado.",
        ["This item cannot be painted."] = "Este item não pode ser pintado.",
        ["This object has attached saved state and is view-only in this pass."] = "Este objeto tem estado salvo associado e é somente para visualização nesta versão.",
        ["This object's footprint is not supported."] = "A área deste objeto não é suportada.",
        ["This object's occupied cells do not match its supported footprint."] = "As células ocupadas por este objeto não correspondem à área suportada.",
        ["This pass edits beds, sofas, cushions and toys. Other objects are view-only."] = "Esta versão edita camas, sofás, almofadas e brinquedos. Os outros objetos são somente para visualização.",
        ["This photo save version is not supported."] = "Esta versão do save de fotos não é suportada.",
        ["This save version is not supported."] = "Esta versão do save não é suportada.",
        ["This Photo Op has unsupported photo data."] = "Este Ponto de foto tem dados de foto não suportados.",
        ["Crafting"] = "Criação",
        ["Cooking"] = "Culinária",
        ["Pokédex"] = "Pokédex",
        ["Habitats"] = "Habitats",
        ["Registered"] = "Registrado",
        ["Seen"] = "Visto",
        ["Not seen"] = "Não visto",
        ["Built"] = "Construído",
        ["Discovered"] = "Descoberto",
        ["Undiscovered"] = "Não descoberto",
        ["Not learned"] = "Não aprendido",
        ["Known"] = "Conhecido",
        ["Unknown"] = "Desconhecido",
        ["Register all"] = "Registrar todos",
        ["Register"] = "Registrar",
        ["Record all built"] = "Registrar todos os construídos",
        ["Record built"] = "Registrar construído",
        ["Mark all known"] = "Marcar todos como conhecidos",
        ["Mark known"] = "Marcar como conhecido",
        ["Mark seen"] = "Marcar como visto",
        ["Discover"] = "Descobrir",
        ["Applies to the whole selected catalogue."] = "Vale para todo o catálogo selecionado.",
        ["Catalogue isn’t available for this save version."] = "O catálogo não está disponível nesta versão do save.",
        ["{0} of {1} entries · {2} complete"] = "{0} de {1} entradas · {2} completas",
        ["Frames"] = "Molduras",
        ["Filters"] = "Filtros",
        ["Photo {0}"] = "Foto {0}",
        ["No photo"] = "Sem foto",
        ["Preview unavailable"] = "Pré-visualização indisponível",
        ["JPEG image (*.jpg)|*.jpg"] = "Imagem JPEG (*.jpg)|*.jpg",
        ["Select a photo."] = "Selecione uma foto.",
        ["Choose a location outside the opened save folder."] = "Escolha um local fora da pasta do save aberto.",
        ["Reaction wheel order"] = "Ordem da roda de reações",
        ["Reaction"] = "Reação",
        ["Dive unlocked"] = "Mergulho desbloqueado",
        ["Food boost unlocked"] = "Bônus de comida desbloqueado",
        ["Absorption unlocked"] = "Absorção desbloqueada",
        ["Skills and reactions aren’t available for this save version."] = "Habilidades e reações não estão disponíveis nesta versão do save.",
        ["{0} of {1} reactions learned"] = "{0} de {1} reações aprendidas",
        ["{0} of {1} moves learned"] = "{0} de {1} golpes aprendidos",
        ["Saved reaction {0}"] = "Reação salva {0}",
        ["Saved move {0}"] = "Golpe salvo {0}",
        ["No home"] = "Sem casa",
        ["All areas"] = "Todas as áreas",
        ["Area {0}"] = "Área {0}",
        ["Villager editing is not available for this save version."] = "A edição de moradores não está disponível nesta versão do save.",
        ["{0} of {1} villagers"] = "{0} de {1} moradores",
        ["No home assigned."] = "Nenhuma casa atribuída.",
        ["{0}\r\nHome ID: {1}\r\nLast home block: {2}, {3}, {4}"] = "{0}\r\nID da casa: {1}\r\nÚltimo bloco da casa: {2}, {3}, {4}",
        ["No areas are available."] = "Nenhuma área disponível.",
        ["{0:N0} placed objects"] = "{0:N0} objetos colocados",
        ["{0:N0} of {1:N0} placed objects"] = "{0:N0} de {1:N0} objetos colocados",
        ["Press Set to place."] = "Clique em Aplicar para posicionar.",
        ["Right-click a map cell to position this object, then press Set."] = "Clique com o botão direito numa célula do mapa para posicionar este objeto e depois clique em Aplicar.",
        ["Flags aren’t available for this save version."] = "As flags não estão disponíveis nesta versão do save.",
        ["{0} of {1} flags"] = "{0} de {1} flags",
        ["Color {0}"] = "Cor {0}",
        ["Pattern {0}"] = "Padrão {0}",
        ["Unknown ({0})"] = "Desconhecido ({0})",
        ["Hide gallery"] = "Ocultar galeria",
        ["Fills big storage boxes with one stack of each item you choose. It works BEFORE you place the boxes: each big storage box you place gets the next free box number (1, 2, 3...) and the game shows whatever is stored under that number.\r\n\r\n1. Press Scan map. First box to fill is set to the next free number.\r\n2. Tick the categories you want (they are the same ones the game uses). The number of boxes is set for you.\r\n3. Press Fill boxes, then File > Export save copy, load it in the game and place that many big storage boxes anywhere.\r\n\r\nEach big box holds 60 stacks. Always keep a backup of your save."] = "Preenche as big storage boxes com uma pilha de cada item que você escolher. Funciona ANTES de você colocar as caixas: cada big storage box que você colocar recebe o próximo número livre (1, 2, 3...) e o jogo mostra o que estiver guardado nesse número.\r\n\r\n1. Clique em Ler mapa. A primeira caixa a preencher é ajustada para o próximo número livre.\r\n2. Marque as categorias que quiser (são as mesmas do jogo). O número de caixas é ajustado sozinho.\r\n3. Clique em Preencher caixas, depois Arquivo > Exportar cópia do save, carregue no jogo e coloque essa quantidade de big storage boxes em qualquer lugar.\r\n\r\nCada big box guarda 60 pilhas. Mantenha sempre um backup do seu save.",
        ["Order:"] = "Ordem:",
        ["Category, then name"] = "Categoria, depois nome",
        ["Category, then item number"] = "Categoria, depois número do item",
        ["Item number only"] = "Só pelo número do item",
        ["Start each category in a new box"] = "Começar cada categoria numa caixa nova",
        ["Categories to include:"] = "Categorias a incluir:",
        ["All"] = "Todas",
        ["{0} items chosen. They need {1} big storage boxes."] = "{0} itens escolhidos. Precisam de {1} big storage boxes.",
        ["Tick at least one category first."] = "Marque pelo menos uma categoria primeiro.",
        ["Filled boxes {0} to {1} with {2} items. Use File > Export save copy, then place {3} big storage boxes in the game."] = "Caixas {0} a {1} preenchidas com {2} itens. Use Arquivo > Exportar cópia do save e depois coloque {3} big storage boxes no jogo.",
        ["Furniture"] = "Móveis",
        ["Misc."] = "Diversos",
        ["Outdoor"] = "Ao ar livre",
        ["Utilities"] = "Utilidades",
        ["Buildings"] = "Construção",
        ["Blocks"] = "Blocos",
        ["Kits"] = "Kits",
        ["Nature"] = "Natureza",
        ["Food"] = "Comida",
        ["Materials"] = "Materiais",
        ["Key Items"] = "Itens-chave",
        ["Accessories"] = "Acessórios",
        ["Other"] = "Outros",
        ["Apply color / pattern to the selected slots"] = "Aplicar cor / padrão nos slots selecionados",
        ["Painted {0} slot(s)."] = "{0} slot(s) pintados.",
        ["{0} slot(s) were left as they were because that item cannot take this color or pattern."] = "{0} slot(s) ficaram como estavam porque esse item não aceita essa cor ou padrão.",
        ["Show &changes since the save was opened..."] = "Mostrar as &mudanças desde que o save foi aberto...",
        ["Player name: {0} -> {1}"] = "Nome do jogador: {0} -> {1}",
        ["Life coins: {0} -> {1}"] = "Moedas de vida: {0} -> {1}",
        ["Bag: {0} slot(s) changed."] = "Bolsa: {0} slot(s) alterados.",
        ["slot {0}: {1} -> {2}"] = "slot {0}: {1} -> {2}",
        ["... and {0} more."] = "... e mais {0}.",
        ["Big storage boxes: {0} box(es) changed."] = "Big storage boxes: {0} caixa(s) alteradas.",
        ["box {0}: {1} slot(s) changed"] = "caixa {0}: {1} slot(s) alterados",
        ["The big storage boxes could not be compared."] = "Não foi possível comparar as big storage boxes.",
        ["No changes found in the player, the bag or the big storage boxes."] = "Nenhuma mudança encontrada no jogador, na bolsa ou nas big storage boxes.",
        ["Changes to the map, villagers, skills, flags, photos and catalogue are not listed here."] = "Mudanças no mapa, moradores, habilidades, flags, fotos e catálogo não aparecem nesta lista.",
        ["empty"] = "vazio",
        ["Changes since the save was opened:"] = "Mudanças desde que o save foi aberto:",
        ["Choose the folder and export?"] = "Escolher a pasta e exportar?",
        ["The old files were saved in:\r\n{0}"] = "Os arquivos antigos foram guardados em:\r\n{0}",
        ["The folder to export again is no longer a save folder."] = "A pasta da exportação anterior não é mais uma pasta de save.",
        ["Save to the same &folder (with backup)"] = "Salvar na mesma &pasta (com backup)",
        ["Next time you can use File > Save to the same folder (with backup)."] = "Da próxima vez você pode usar Arquivo > Salvar na mesma pasta (com backup).",
        ["Select a new, empty folder for the edited save, or the same folder to write over it (a backup is made)"] = "Escolha uma pasta nova e vazia para o save editado, ou a mesma pasta para gravar por cima (é feito um backup)",
        ["Write the changes over this folder?\r\n{0}\r\n\r\nThe old files are copied to a backup folder first."] = "Gravar as mudanças por cima desta pasta?\r\n{0}\r\n\r\nOs arquivos antigos são copiados antes para uma pasta de backup.",
        ["Nothing changed in the folder."] = "Nada mudou na pasta.",
        ["Nothing changed in the folder, so no file was written."] = "Nada mudou na pasta, então nenhum arquivo foi gravado.",
        ["Saved over {0}"] = "Gravado por cima de {0}",
        ["The edited save was written over the folder and verified. Files written: {0}."] = "O save editado foi gravado por cima da pasta e verificado. Arquivos gravados: {0}.",
        ["The save folder is not there anymore:\r\n{0}"] = "A pasta do save não existe mais:\r\n{0}",
        ["There are not enough slots from there: {0} needed, {1} available. Nothing was moved."] = "Não há slots suficientes a partir dali: são necessários {0}, só há {1}. Nada foi movido.",
        ["Moved {0} slot(s) by dragging."] = "{0} slot(s) movido(s) arrastando.",
        ["Copied {0} slot(s) by dragging."] = "{0} slot(s) copiado(s) arrastando.",
        ["No items found"] = "Nenhum item encontrado",
        ["Languages"] = "Idiomas",
        ["on screen"] = "na tela",
        ["Only the language on screen"] = "Só o idioma da tela",
        ["Search"] = "Pesquisar",
        ["Several slots"] = "Vários slots",
        ["Between the box and the bag"] = "Entre a caixa e a bolsa",
        ["English"] = "Inglês",
        ["Portuguese"] = "Português",
        ["German"] = "Alemão",
        ["Spanish"] = "Espanhol",
        ["French"] = "Francês",
        ["Italian"] = "Italiano",
        ["Japanese"] = "Japonês",
        ["Korean"] = "Coreano",
        ["Chinese (Simplified)"] = "Chinês (simplificado)",
        ["Chinese (Traditional)"] = "Chinês (tradicional)",
        ["All categories"] = "Todas as categorias",
        ["All favorites"] = "Todos os favoritos",
        ["POKÉMON FAVORITE"] = "FAVORITO DOS POKÉMON",
        ["No favorite data for this item"] = "Sem dados de favoritos para este item",
        ["No favorite data"] = "Sem dados de favorito",
        ["No category"] = "Sem categoria",
        ["Description in {0}"] = "Descrição em {0}",
        ["Group by:"] = "Agrupar por:",
        ["Not grouped"] = "Nada",
        ["Favorite"] = "Favorito",
        ["Category"] = "Categoria",
        ["Any color"] = "Qualquer cor",
        ["Can be painted"] = "Pode ser pintado",
        ["Can have a pattern"] = "Aceita padrão",
        ["Cannot be painted"] = "Não pode ser pintado",
        ["Portuguese item and text names come from the fan translation by LucianoNeo (github.com/LucianoNeo/pokemon-pokopia-pt-br)."] = "Os nomes em português vêm da tradução de fã feita por LucianoNeo (github.com/LucianoNeo/pokemon-pokopia-pt-br).",
        ["All states"] = "Todos os estados",
        ["State:"] = "Estado:",
        ["{0}/{1} complete ({2}%)"] = "{0}/{1} completos ({2}%)",
        ["Allow moving objects"] = "Permitir mover objetos",
        ["Restore all"] = "Restaurar tudo",
        ["Moving is locked. Tick “Allow moving objects” to change this object."] = "Mover está bloqueado. Marque “Permitir mover objetos” para alterar este objeto.",
        ["Put every moved or replaced object, in every area, back as it was when the save was opened?"] = "Colocar todos os objetos movidos ou trocados, em todas as áreas, de volta como estavam quando o save foi aberto?",
        ["Map restored: {0} change(s) undone. You can still use Undo."] = "Mapa restaurado: {0} alteração(ões) desfeita(s). Você ainda pode usar Desfazer.",
        ["Nothing to redo."] = "Nada para refazer.",
        ["Redone: {0} slot(s) changed again."] = "Refeito: {0} slot(s) alterado(s) de novo.",
        ["Undone."] = "Desfeito.",
        ["Redone."] = "Refeito.",
        ["Max friendship (all)"] = "Amizade máxima (todos)",
        ["Finish name talks (all)"] = "Concluir nomes (todos)",
        ["Set the friendship points of all {0} villagers to the maximum ({1})?"] = "Colocar os pontos de amizade dos {0} moradores no máximo ({1})?",
        ["Mark the name conversation as completed for all {0} villagers?"] = "Marcar a conversa do nome como concluída para os {0} moradores?",
        ["Changed only"] = "Só alterados",
        ["Enable all shown"] = "Ativar os mostrados",
        ["Disable all shown"] = "Desativar os mostrados",
        ["Enable the {0} flags shown that are off? Flags may affect gameplay progression."] = "Ativar as {0} flags mostradas que estão desligadas? Flags podem afetar a progressão do jogo.",
        ["Disable the {0} flags shown that are on? Flags may affect gameplay progression."] = "Desativar as {0} flags mostradas que estão ligadas? Flags podem afetar a progressão do jogo.",
        ["&Edit"] = "&Editar",
        ["&Theme"] = "&Tema",
        ["&Light (Windows)"] = "&Claro (Windows)",
        ["&Dark"] = "&Escuro",
        ["The new look is used the next time you open PokoHex. Close it and open it again."] = "O novo visual é usado na próxima vez que você abrir o PokoHex. Feche e abra de novo.",
        ["&Undo"] = "&Desfazer",
        ["&Redo"] = "&Refazer",
        ["&Copy"] = "&Copiar",
        ["Cu&t"] = "Re&cortar",
        ["&Paste"] = "C&olar",
        ["Paste into &empty slots"] = "Colar nos slots &vazios",
        ["&Duplicate"] = "D&uplicar",
        ["C&lear"] = "&Limpar",
        ["Select &all"] = "Selecionar &tudo",
        ["&Help"] = "A&juda",
        ["&Shortcuts and marks..."] = "&Atalhos e marcas...",
        ["Shortcuts"] = "Atalhos",
        ["Ctrl+O   open a save folder"] = "Ctrl+O   abrir uma pasta de save",
        ["Ctrl+S   export a copy of the save"] = "Ctrl+S   exportar uma cópia do save",
        ["Ctrl+Shift+S   save to the same folder (with backup)"] = "Ctrl+Shift+S   salvar na mesma pasta (com backup)",
        ["Ctrl+Z   undo (in the tab that is open)"] = "Ctrl+Z   desfazer (na aba que está aberta)",
        ["Ctrl+Y or Ctrl+Shift+Z   redo"] = "Ctrl+Y ou Ctrl+Shift+Z   refazer",
        ["Items and Storage:"] = "Bolsa e Storage:",
        ["Ctrl+C copy, Ctrl+X cut, Ctrl+V paste, Ctrl+Shift+V paste into empty slots"] = "Ctrl+C copiar, Ctrl+X recortar, Ctrl+V colar, Ctrl+Shift+V colar nos slots vazios",
        ["Ctrl+D duplicate, Del clear, Ctrl+A select all"] = "Ctrl+D duplicar, Del limpar, Ctrl+A selecionar tudo",
        ["Drag with the mouse to move slots; hold Ctrl to copy them"] = "Arraste com o mouse para mover slots; segure Ctrl para copiá-los",
        ["Marks on the tabs:"] = "Marcas nas abas:",
        ["Orange dot: something was changed but not applied yet (press Set)."] = "Bolinha laranja: algo foi alterado mas ainda não foi aplicado (aperte Aplicar).",
        ["Warning triangle: risky tab. Wrong changes can break the save, so keep a backup."] = "Triângulo de aviso: aba arriscada. Alterações erradas podem estragar o save, então mantenha um backup.",
        ["An asterisk (*) in the window title: there are changes not exported yet."] = "Um asterisco (*) no título da janela: há alterações ainda não exportadas.",
        ["Changed but not applied yet. Press Set to apply."] = "Alterado, mas ainda não aplicado. Aperte Aplicar para aplicar.",
        ["Risky tab: wrong changes can break the save. Keep a backup."] = "Aba arriscada: alterações erradas podem estragar o save. Mantenha um backup.",
        ["There are changes that were not exported yet. If you close now, they will be lost.\r\n\r\nUse File > Export (Ctrl+S) first to keep them.\r\n\r\nClose anyway?"] = "Há alterações que ainda não foram exportadas. Se você fechar agora, elas serão perdidas.\r\n\r\nUse Arquivo > Exportar (Ctrl+S) antes para guardá-las.\r\n\r\nFechar mesmo assim?",
        ["There are changes that were not exported yet. If you open another save now, they will be lost.\r\n\r\nOpen the other save anyway?"] = "Há alterações que ainda não foram exportadas. Se você abrir outro save agora, elas serão perdidas.\r\n\r\nAbrir o outro save mesmo assim?",
        // Favorites tab
        ["Category:"] = "Categoria:",
        ["Sort by:"] = "Ordenar por:",
        ["All categories"] = "Todas as categorias",
        ["Most favorites matched first"] = "Mais favoritos combinando primeiro",
        ["Name (A to Z)"] = "Nome (A a Z)",
        ["Category, then name"] = "Categoria, depois nome",
        ["Favorites"] = "Favoritos",
        ["Pokémon"] = "Pokémon",
        ["Origin"] = "Origem",
        ["Liked as"] = "Gostam por ser",
        ["Matches"] = "Combina",
        ["Likes (click to turn on or off):"] = "Gosta de (clique para ligar ou desligar):",
        ["Amount of each:"] = "Quantidade de cada:",
        ["Send to:"] = "Enviar para:",
        ["Send selected items"] = "Enviar itens escolhidos",
        ["All Pokémon"] = "Todos os Pokémon",
        ["Normal"] = "Normal",
        ["Event"] = "Evento",
        ["Bubbly"] = "Bubbly",
        ["Bag (main bar)"] = "Bolsa (barra principal)",
        ["Bag (secondary bar)"] = "Bolsa (barra secundária)",
        ["Storage (box open in the Storage tab)"] = "Armazenamento (caixa aberta na aba Armazenamento)",
        ["Origin: {0}"] = "Origem: {0}",
        ["{0} item(s) in the list, {1} selected."] = "{0} item(ns) na lista, {1} escolhido(s).",
        ["Choose the items first (click them in the list; Ctrl or Shift selects more than one)."] = "Escolha os itens primeiro (clique neles na lista; Ctrl ou Shift escolhe mais de um).",
        ["The storage boxes were not read yet. Open the Storage tab and press Scan map first."] = "As caixas de armazenamento ainda não foram lidas. Abra a aba Armazenamento e aperte Ler mapa antes.",
        ["There is no free slot there."] = "Não há espaço livre lá.",
        ["There are only {0} free slot(s) and you chose {1} items. Send the first {0}?"] = "Só há {0} espaço(s) livre(s) e você escolheu {1} itens. Enviar os {0} primeiros?",
        ["{0} item(s) sent. Ctrl+Z undoes it."] = "{0} item(ns) enviado(s). Ctrl+Z desfaz.",
        ["{0} item(s) sent."] = "{0} item(ns) enviado(s).",
        ["Favorites of the Pokémon: data from PokopiaDex (pokopiadex.com)."] = "Favoritos dos Pokémon: dados do PokopiaDex (pokopiadex.com).",
        // Opening screen and version
        ["Show the &opening screen"] = "Mostrar a tela de &abertura",
        ["Version {0}"] = "Versão {0}",
    };
}

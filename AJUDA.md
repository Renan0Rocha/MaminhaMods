# Ajuda do MaminhaMods (BoplMorePlayers)

## Mandar o mod para os amigos

O link é sempre o mesmo e traz a versão mais nova. Só é preciso mandar uma vez: depois, cada um atualiza pelo botão que aparece
no menu do jogo.

```
BoplMorePlayers: Bopl Battle com até 8 pessoas
Para jogar online, todos precisam instalar.
https://github.com/Renan0Rocha/MaminhaMods/releases/latest/download/BoplMorePlayers.zip

1. Feche o jogo, baixe o ZIP pelo link e abra.
2. Dê dois cliques em Instalar.
   Se o Windows disser que o fornecedor não pôde ser verificado, clique em Executar.
   Se aparecer "O Windows protegeu o computador", clique em Mais informações e depois em Executar assim mesmo.
3. Abra o jogo pela Steam. No canto inferior direito do menu tem de aparecer: 2.5.1 + BoplMorePlayers

Quando sair versão nova, aparece um botão ATUALIZAR no menu do jogo: clique, espere e abra o jogo de novo.

Para tirar o mod: feche o jogo e dê dois cliques em Desinstalar.

Se o Instalar não funcionar, copie à mão:
DE: a pasta BepInEx e os arquivos winhttp e doorstop_config, que vêm no ZIP
PARA: C:\Program Files (x86)\Steam\steamapps\common\Bopl Battle
(Se a sua Steam fica em outro lugar: na Steam, botão direito em Bopl Battle > Gerenciar > Explorar arquivos locais.)
```

---

## Se alguém tiver problema

**"Could not join Lobby due to version mismatch"**
Alguém está sem o mod ou com outra versão. Todos precisam ver o mesmo texto no canto do menu. Quem estiver com a versão antiga
clica em ATUALIZAR no canto inferior direito. Quem não vir o texto do mod deve instalá-lo.

**O botão ATUALIZAR não aparece, ou a atualização não dá certo**
As versões até a 0.8.0 usavam o endereço antigo do GitHub. Depois que a 0.9.0 sair, feche o jogo e instale o ZIP novo
uma vez. O botão só aparece quando existe uma versão mais recente e o jogo consegue acessar o GitHub.
Quem usa o Thunderstore atualiza pelo gerenciador.

**O texto do mod não aparece no menu**
Abra o jogo pela Steam, não pelo Thunderstore: por lá, ele só carrega os mods de lá. Se não resolver, abra o Instalar de
novo: ele regrava tudo. Se copiou à mão, a pasta `BepInEx` e o arquivo `winhttp.dll` têm de estar ao lado do `BoplBattle.exe`, e
não dentro de outra pasta. Não use junto com outros mods de mais jogadores (MoreBopl, FixedMoreBopl).

**O `winhttp.dll` some da pasta do jogo**
Foi o antivírus: alguns desconfiam desse arquivo, porque é ele que carrega o mod. Ele é igual ao do BepInEx oficial.
Restaure-o pelo histórico do antivírus.

**O Windows bloqueia e não oferece "Executar assim mesmo"**
Deve ser o Controle Inteligente de Aplicativos do Windows 11, que
[não deixa liberar um programa só](https://support.microsoft.com/pt-br/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions).
A saída é desligá-lo na Segurança do Windows, e isso é decisão de cada um.

**O Instalar diz que não achou o Bopl Battle**
Copie à mão, como na mensagem.

**Um amigo não aparece na sala de alguém, ou nunca fica pronto**
Ele fecha o jogo e entra de novo pelo convite.

**Alguém chegou depois de a partida começar**
O jogo só deixa entrar quem chega enquanto vocês estão na sala. No placar entre as rodadas, voltem para a sala e convidem de
novo.

**Alguém precisa ir embora**
É só fechar o jogo, na sala ou no meio da partida: os outros continuam juntos. Já o SAIR do menu de pausa encerra a partida
de todos e leva o grupo para a sala.

**Alguém voltou para o menu com "Sua internet caiu", ou todos voltaram com "... was disconnected"**
Alguém ficou 10 segundos sem conexão. Com 5 ou mais pessoas, só quem caiu sai da partida, e entra de novo pelo convite quando o
grupo voltar para a sala. Com até 4, todos voltam ao menu, como no jogo original, e é só convidar de novo.

**O jogo engasga**
Com 5 ou mais pessoas, quem engasga é quem está com a internet ruim: essa pessoa fecha os downloads ou troca o Wi-Fi pelo cabo.
Se engasga para todos, é a internet de quem junta os comandos: na primeira rodada, quem criou a sala. Se ela falhar, o mod passa
essa tarefa para outra pessoa na rodada seguinte. Com até 4 pessoas é como no jogo original: todos esperam a conexão mais lenta.
O `BepInEx\LogOutput.log`, na pasta do jogo, diz de quem foi, nas linhas "Rede da rodada".

**No mesmo PC, só aparecem 4 vagas**
É assim mesmo: quando elas enchem, aparece mais uma, e assim até 8. Para entrar, cada pessoa aperta A no próprio controle (X
nos de PlayStation), e uma delas pode usar o teclado e o mouse.

**No mesmo PC, um controle não responde**
Na Steam, botão direito em Bopl Battle > Propriedades > Controle, e mude a opção do Steam Input: se estiver ativado,
desative; se estiver desativado, ative. Depois abra o jogo de novo.

**Quero jogar com quem não tem o mod, ou com desconhecidos**
Com o mod, cada um só entra em salas de quem tem a mesma versão dele. Para voltar ao jogo original, abra o Desinstalar; para
usar o mod de novo, abra o Instalar.

**Quero remover o mod**
Feche o jogo e dê dois cliques em Desinstalar, mesmo que os arquivos tenham sido copiados à mão. Quem usou o Instalar também
pode remover em Configurações do Windows > Aplicativos > Aplicativos instalados. As duas formas tiram junto o BepInEx: quem usa
outros mods na pasta do jogo deve só apagar o `BoplMorePlayers.dll`, que fica em `BepInEx\plugins`.

**Queremos jogar em duplas ou trios**
Escolham a mesma cor de time. Quem entra na sala começa em uma cor que ninguém está usando, e a seta passa por todas as 8, também
pelas que já têm gente. O COMEÇAR! só libera com pelo menos dois times.

# BoplMorePlayers

Bopl Battle com até **8 pessoas**, online ou no mesmo PC. O jogo original para em 4.

*English: BepInEx mod for Bopl Battle 2.5.1 that raises the player limit from 4 to 8, both online (Steam invites) and on the
same PC, and adds 26 lava maps. Close the game, download the ZIP below and double-click `Instalar` inside it. Everyone in the room
needs the mod, in the same version; new versions show up as a button in the main menu.*

![Oito pessoas em uma partida](docs/partida.jpg)

## Instalar

1. Feche o jogo.
2. Baixe o **[BoplMorePlayers.zip](../../releases/latest/download/BoplMorePlayers.zip)** e abra-o.
3. Dê dois cliques em **Instalar**. O Windows pode avisar que não conhece o arquivo: ele não tem assinatura digital, que é paga.
4. Abra o jogo pela Steam. No canto inferior direito do menu aparece `2.5.1 + BoplMorePlayers` e a versão.

Para jogar online, todos da sala precisam do mod. Para tirar, feche o jogo e abra o **Desinstalar**, que vem no mesmo ZIP.

## Atualizar

Quando sai uma versão nova, aparece o botão **ATUALIZAR** no menu do jogo. Clique, espere baixar e abra o jogo de novo. Quem está
em versões diferentes não entra na mesma sala. O que mudou em cada uma está no [CHANGELOG.md](CHANGELOG.md).

## O que muda no jogo

- Até 8 pessoas, com 8 cores de time. Quem escolhe a mesma cor joga junto, como no original.
- Com 5 ou mais pessoas online, um engasgo na internet de um convidado trava só a tela dele, e não a de todos.
- Lugares de nascer para 8 em todos os mapas, e telas de sala, placar e empate adaptadas.
- Quem fecha o jogo depois de uma partida não desfaz mais o grupo.
- 26 mapas de lava. Na maioria, um gêiser avisa 1 segundo antes e mata quem estiver em cima. Em muitos, as pedras afundam, andam,
  giram ou racham, e em alguns a lava sobe ou cai do alto. Um deles sai em cada partida, em uma rodada surpresa entre a 2ª e a 10ª.

## Tempestade

Vale também em partidas locais. A partir do quinto segundo, cada personagem acumula exposição nos 25% superiores da arena,
medidos entre a água e o teto do mapa. A nuvem aparece com 6 segundos de exposição, solta faíscas com 8 e trava a mira com 9.
O raio cai com 10. Saia de lado no último segundo para esquivar. Descer por 3 segundos zera o contador, trocar de bloco no alto não.

O primeiro e o segundo raios empurram para baixo. A partir do terceiro, a descarga mata qualquer personagem desprotegido
no caminho. O intervalo entre raios é de 5 segundos e cai para 2 depois de um minuto de rodada. Parar o tempo pausa a tempestade.

O primeiro bloco no caminho protege quem está embaixo. Ele quebra com 3 impactos, ou 2 se encolhido e 4 se ampliado.
O dano desaparece após 15 segundos sem novos impactos. Um ímã puxando pode desviar o raio e um buraco negro pode absorvê-lo.
Granadas lançadas, minas, fumaça inflamável e motores podem ser atingidos.

Se algo não der certo, veja o
[AJUDA.md](AJUDA.md).

## Para quem programa

O mod é um plugin de BepInEx 5 em C#, com patches de Harmony. Para compilar, é preciso ter o jogo instalado e o SDK do .NET:

```powershell
dotnet build src -c Release
dotnet test tests\BoplMorePlayers.Tests
```

Para testar uma partida online sem a Steam, o simulador abre várias cópias do jogo no mesmo PC, cada uma com um robô jogando. O jogo
de verdade precisa estar fechado:

```powershell
dotnet build tests\LocalMultiplayer -c Release
.\tests\LocalMultiplayer\rodar.ps1 -Copias 5 -Pasta C:\Temp\bopl-teste
```

Para testar os raios, acrescente `-Parados -Rodadas 1 -Copias 2 -Camper` ao simulador, substituindo o número de cópias.
O primeiro robô fica suspenso no alto. Use `-Tempestade` no lugar de `-Camper` para expor todos desde o chão.
Com `-ComJanela 0`, a primeira cópia fotografa o aviso, o raio e o dano na plataforma.

Para jogar você mesmo contra 7 robôs, no mapa de lava, compile os dois e dê dois cliques em `tests\LocalMultiplayer\jogar.cmd`. Ele
usa a DLL recém-compilada, e não a que está instalada.

Para publicar uma versão:

1. Mude a constante `Version` em `src\Plugin.cs`.
2. Escreva no [CHANGELOG.md](CHANGELOG.md) o que mudou. A primeira frase aparece embaixo do botão ATUALIZAR e tem até 90 letras.
3. Faça o commit e rode `.\publicar.ps1`: ele testa, monta os arquivos e publica no GitHub.
4. Para o Thunderstore, o site de mods da comunidade, escreva a mudança também em
   [pacote/thunderstore/CHANGELOG.md](pacote/thunderstore/CHANGELOG.md), em inglês, rode `.\pacote\thunderstore\montar.ps1` e envie o
   ZIP pela [página de envio](https://thunderstore.io/package/create/). É o mesmo mod, sem o botão ATUALIZAR: lá quem atualiza é o
   gerenciador de mods.

Os dois lugares têm de receber a mesma versão, porque quem está em versões diferentes não entra na mesma sala.

Se uma versão sair com defeito, publique uma maior com o conserto: apagar a ruim não traz de volta quem já atualizou.

## Licença

[MIT](LICENSE). O ZIP inclui, sem mudanças, o [BepInEx 5.4.23.5](https://github.com/BepInEx/BepInEx/tree/v5.4.23.5) e os
componentes dele, cada um com a [própria licença](pacote/LICENCAS.txt). Este projeto não tem ligação com quem fez o Bopl Battle.

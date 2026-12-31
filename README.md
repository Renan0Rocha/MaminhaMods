# MaminhaMods

Jogue **Bopl Battle 2.5.1 com até 8 pessoas** no mesmo PC ou por convite da Steam. Escolha entre 8 cores de time
e enfrente a tempestade elétrica e 26 mapas de lava.

[Baixar para Windows](https://github.com/Renan0Rocha/MaminhaMods/releases/latest/download/BoplMorePlayers.zip) ·
[Histórico de versões](CHANGELOG.md) · [Ajuda](AJUDA.md) · [English](pacote/thunderstore/README.md)

O repositório mudou de nome. O jogo, o instalador e o Thunderstore ainda identificam o mod como **BoplMorePlayers**.
Todos na sala precisam da mesma versão.

![Oito pessoas em uma partida](docs/partida.jpg)

## Instalar

1. Feche o jogo.
2. Baixe e extraia o [BoplMorePlayers.zip](https://github.com/Renan0Rocha/MaminhaMods/releases/latest/download/BoplMorePlayers.zip).
3. Abra **Instalar.msi**. O instalador não tem assinatura digital e o Windows pode exibir um aviso.
4. Abra o jogo pela Steam. No canto inferior direito do menu aparece `2.5.1 + BoplMorePlayers` e a versão.

Para jogar online, todos da sala precisam do mod. Para tirar, feche o jogo e abra o **Desinstalar**, que vem no mesmo ZIP.

## Atualizar

**Já usava a versão 0.8.0 ou anterior?** O atualizador antigo procura o endereço anterior do GitHub.
Instale pelo ZIP novo uma vez para voltar a receber avisos.

Na edição do GitHub a partir da 0.9.0, clique em **Novidades** acima da versão, no canto inferior direito do menu,
para ler os três últimos resumos. Quando houver uma versão nova, clique em **Atualizar**, espere o download,
clique em **Fechar o jogo** e abra-o outra vez pela Steam.

Se usa o Thunderstore, atualize pelo gerenciador de mods.

## O que muda no jogo

- Até 8 pessoas, com 8 cores de time. Quem escolhe a mesma cor joga junto, como no original.
- Com 5 ou mais pessoas online, um engasgo na internet de um convidado trava só a tela dele, e não a de todos.
- Lugares de nascer para 8 em todos os mapas, e telas de sala, placar e empate adaptadas.
- Quem fecha o jogo depois de uma partida não desfaz mais o grupo.
- 26 mapas de lava. Na maioria, um gêiser avisa 1 segundo antes e mata quem estiver em cima. Em muitos, as pedras afundam, andam,
  giram ou racham, e em alguns a lava sobe ou cai do alto. Eles entram no sorteio com os 124 mapas do jogo.
- Condições raras nos mapas do jogo, no máximo uma por rodada: gravidade baixa, chuva de meteoros e água subindo.

## Escudão

Escolha **Escudão** no fim da lista de habilidades do jogo completo. Aperte o botão uma vez e aponte o mouse ou
o analógico para a ameaça. O escudo acompanha a mira por 2 segundos e guarda a última direção se você soltar o analógico.
A recarga de 6 segundos começa na ativação. Usar outra habilidade recolhe o escudo.

- O arco de 120° protege quem segura o escudo contra projéteis, laser, explosões e colisões letais de frente.
- Mire contra a trajetória da flecha ou do laser. Para minas e granadas, mire no centro da explosão.
- A flecha bloqueada fica presa no escudo e some com ele.
- Golpes pelas costas, empurrões, esmagamento, lava, buraco negro e a tempestade continuam perigosos.
  O escudo não reflete tiros nem protege aliados atrás de você, mas a flecha para nele.

## Tempestade

Vale também em partidas locais. Nos mapas do espaço não cai raio: lá a gravidade é menor, e todos passam mais tempo no alto.

A partir do quinto segundo, cada personagem acumula exposição nos 25% superiores da arena, medidos entre a água e o teto do mapa.
Com 6 segundos de exposição, nuvens descem e cobrem todo o alto da tela, mais baixas e mais claras em cima de quem está na mira.
Com 8, uma bola de energia se forma nelas. Com 9, um facho de luz trava a mira, e o raio cai com 10. Saia de lado no último
segundo para esquivar. Descer por 3 segundos zera o contador, trocar de bloco no alto não.

A luz azul avisa que o primeiro raio vai empurrar para baixo. A luz vermelha avisa que o próximo raio mata. Isso vale a partir
do segundo raio da sequência, mesmo se você desviou do primeiro.
Qualquer personagem desprotegido no caminho pode ser atingido. O intervalo entre raios é de 5 segundos e cai para 2
depois de um minuto de rodada. Parar o tempo pausa a tempestade.

O primeiro bloco no caminho protege quem está embaixo. Ele quebra com 3 impactos, ou 2 se encolhido e 4 se ampliado.
O dano desaparece após 15 segundos sem novos impactos. Um ímã puxando pode desviar o raio e um buraco negro pode absorvê-lo.
Granadas lançadas, minas, fumaça inflamável e motores podem ser atingidos.

Se algo não der certo, veja o
[AJUDA.md](AJUDA.md).

## Para quem programa

O mod usa BepInEx 5 e Harmony. Para compilar e testar, instale o Bopl Battle e o SDK do .NET 10.

```powershell
dotnet build src -c Release -p:BoplProfile=none
dotnet test tests\BoplMorePlayers.Tests -p:BoplProfile=none
```

Para testar uma partida online sem a Steam, o simulador abre várias cópias do jogo no mesmo PC, cada uma com um robô jogando. O jogo
de verdade precisa estar fechado:

```powershell
dotnet build tests\LocalMultiplayer -c Release
.\tests\LocalMultiplayer\rodar.ps1 -Copias 5 -Pasta C:\Temp\bopl-teste
```

Para testar os raios, acrescente `-Parados -Rodadas 1 -Copias 2 -Camper` ao simulador, substituindo o número de cópias.
O primeiro robô fica suspenso no alto. Use `-Tempestade` no lugar de `-Camper` para expor todos desde o chão.
Com `-ComJanela 0`, a primeira cópia fotografa as nuvens, a trava de mira e os impactos.

Para ouvir os efeitos dentro do jogo, compile o mod e o simulador e rode o comando abaixo. Entre na vaga livre,
escolha suas habilidades e comece a rodada. Um robô fica suspenso no centro da arena. Sem interferência, ele recebe
o primeiro raio aos 15 segundos e o segundo aos 20. O volume segue os efeitos sonoros do jogo.

```powershell
.\tests\LocalMultiplayer\rodar.ps1 -Modo jogar -Copias 1 -Niveis 0 -Robos 1 -Camper -Parados -Pasta ".\logs\raios-$([guid]::NewGuid())"
```

Para jogar você mesmo contra 7 robôs, no mapa de lava, compile os dois e dê dois cliques em `tests\LocalMultiplayer\jogar.cmd`. Ele
usa a DLL recém-compilada, e não a que está instalada.

## Publicar uma versão

O script local usa o GitHub CLI (`gh auth login`), as DLLs do jogo e o BepInExPack 5.4.2305 do cache do Thunderstore.
Confira a prévia do menu com `-Modo atualizar -Endereco previa -Copias 1 -ComJanela 0` no simulador.

1. Mude a constante `Version` em `src\Plugin.cs`.
2. Escreva no [CHANGELOG.md](CHANGELOG.md) o que mudou. A primeira linha de texto de cada versão aparece no menu e deve ter até 90 caracteres.
3. Depois do merge, atualize a `main` local e rode `.\publicar.ps1` nela. O script testa, gera o ZIP, a DLL e o `versao.txt`,
   publica a release do commit atual e confere o endereço usado pelo jogo.
4. Para o Thunderstore, o site de mods da comunidade, escreva a mudança também em
   [pacote/thunderstore/CHANGELOG.md](pacote/thunderstore/CHANGELOG.md), em inglês, rode `.\pacote\thunderstore\montar.ps1` e envie o
   ZIP pela [página de envio](https://thunderstore.io/package/create/). É o mesmo mod, sem o botão ATUALIZAR: lá quem atualiza é o
   gerenciador de mods.

Os dois lugares têm de receber a mesma versão, porque quem está em versões diferentes não entra na mesma sala.

Se uma versão sair com defeito, publique uma maior com o conserto: apagar a ruim não traz de volta quem já atualizou.

## Licença

[MIT](LICENSE). O ZIP inclui, sem mudanças, o [BepInEx 5.4.23.5](https://github.com/BepInEx/BepInEx/tree/v5.4.23.5) e os
componentes dele, cada um com a [própria licença](pacote/LICENCAS.txt). Este projeto não tem ligação com quem fez o Bopl Battle.

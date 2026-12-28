@echo off
rem Abre uma copia do jogo para uma pessoa jogar contra robos no mapa de lava, com o mod desta pasta e sem usar o que esta instalado.
rem "jogar.cmd 125" abre outro mapa: 124 = Ilhas, 125 = Vulcao, 126 = Colunas, 127 = Ponte, 128 = Cratera, 129 = Arquipelago,
rem 130 = Gangorras, 131 = Orgao, 132 = Onda, 133 = Deriva, 134 = Baleia, 135 = Prensa, 136 = Contagem final, 137 = Danca das cadeiras,
rem 138 = Mare, 139 = Rodas-gigantes, 140 = Casca fina, 141 = Pulmoes, 142 = Chamines, 143 = Cortina de fogo, 144 = Chuva de brasa,
rem 145 = Balanca, 146 = Cachoeiras, 147 = Esteiras, 148 = Catapultas, 149 = Helice, na ordem de LavaLayout.Maps.
set NIVEL=%1
if "%NIVEL%"=="" set NIVEL=124
rem "jogar.cmd novos" passa pelos mapas 130 a 149, um por rodada.
if "%NIVEL%"=="novos" set NIVEL=130,131,132,133,134,135,136,137,138,139,140,141,142,143,144,145,146,147,148,149
title Bopl Battle: mapa de lava contra 7 robos
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0rodar.ps1" -Modo jogar -Copias 1 -Niveis "%NIVEL%" -Robos 7 -Pasta "%~dp0..\..\logs\jogar"
if errorlevel 1 pause

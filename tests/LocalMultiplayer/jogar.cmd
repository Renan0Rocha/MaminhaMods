@echo off
rem Abre uma copia do jogo para uma pessoa jogar contra robos no mapa de lava, com o mod desta pasta e sem usar o que esta instalado.
rem "jogar.cmd 125" abre outro mapa: 124 = Ilhas, 125 = Vulcao, 126 = Colunas, 127 = Ponte, 128 = Cratera, 129 = Arquipelago, na ordem de LavaLayout.Maps.
set NIVEL=%1
if "%NIVEL%"=="" set NIVEL=124
title Bopl Battle: mapa de lava contra 7 robos
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0rodar.ps1" -Modo jogar -Copias 1 -Niveis %NIVEL% -Robos 7 -Pasta "%~dp0..\..\logs\jogar"
if errorlevel 1 pause

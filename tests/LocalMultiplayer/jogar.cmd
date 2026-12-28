@echo off
rem Abre uma copia do jogo para uma pessoa jogar contra robos no mapa de lava, com o mod desta pasta e sem usar o que esta instalado.
title Bopl Battle: mapa de lava contra 7 robos
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0rodar.ps1" -Modo jogar -Copias 1 -Niveis 124 -Robos 7 -Pasta "%~dp0..\..\logs\jogar"
if errorlevel 1 pause

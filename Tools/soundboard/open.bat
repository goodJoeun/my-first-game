@echo off
rem 소리 들어 보기: 로컬 서버(127.0.0.1:8765)를 띄우고 기본 브라우저로 연다. 창을 닫으면 서버도 끝난다.
start "" http://127.0.0.1:8765/Tools/soundboard/index.html
python -m http.server 8765 --bind 127.0.0.1 -d "%~dp0..\.."

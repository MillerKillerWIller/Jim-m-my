@echo off
call "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat"
cd /d "G:\KI Projekte\Local Projekt\Jim-m-my\NativeHooks"
cmake -G "Ninja" -DCMAKE_BUILD_TYPE=Release ..
ninja
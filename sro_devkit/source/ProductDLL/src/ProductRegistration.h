#pragma once

// Product interface registration (see docs/architecture/PRODUCTDLL_REGISTRATION_NOTES.md).
// Called from DllMain on DLL_PROCESS_ATTACH — mirrors DevKit_DLL/src/DllMain.cpp's
// RegisterObject(&GFX_RUNTIME_CLASS(...)) sequence.

void RegisterProductInterfaces();

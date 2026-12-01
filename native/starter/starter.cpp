// Capri.exe as a native starter: starts .NET Framework 4 in this process and hands over to her core,
// CapriCore.dll beside it. Nothing else: no files written, no network, no other programs started.
// Built once and kept as assets/starter/Capri.exe, so her updates never change Capri.exe; see build-starter.cmd.
#include <windows.h>
#include <metahost.h>
#pragma comment(lib, "mscoree.lib")

static void Say(const wchar_t* what)
{
    MessageBoxW(nullptr, what, L"Capri could not start", MB_OK | MB_ICONERROR);
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int)
{
    OleInitialize(nullptr);
    wchar_t core[MAX_PATH];
    DWORD length = GetModuleFileNameW(nullptr, core, MAX_PATH);
    if (length == 0 || length >= MAX_PATH) { Say(L"Capri's folder couldn't be read."); return 1; }
    wchar_t* slash = wcsrchr(core, L'\\');
    if (!slash || (slash - core) + 15 >= MAX_PATH) { Say(L"Capri's folder couldn't be read."); return 1; }
    wcscpy_s(slash + 1, MAX_PATH - (slash + 1 - core), L"CapriCore.dll");
    if (GetFileAttributesW(core) == INVALID_FILE_ATTRIBUTES) { Say(L"CapriCore.dll is missing. Run Capri's installer again to put her files back."); return 1; }

    ICLRMetaHost* meta = nullptr;
    ICLRRuntimeInfo* info = nullptr;
    ICLRRuntimeHost* host = nullptr;
    DWORD result = 1;
    if (FAILED(CLRCreateInstance(CLSID_CLRMetaHost, IID_PPV_ARGS(&meta))) ||
        FAILED(meta->GetRuntime(L"v4.0.30319", IID_PPV_ARGS(&info))) ||
        FAILED(info->GetInterface(CLSID_CLRRuntimeHost, IID_PPV_ARGS(&host))) ||
        FAILED(host->Start()))
    {
        Say(L"Capri needs the .NET Framework 4.8 that comes with Windows 10 and 11.");
    }
    else if (FAILED(host->ExecuteInDefaultAppDomain(core, L"CapriDesktop.Entry", L"Start", GetCommandLineW(), &result)))
    {
        Say(L"CapriCore.dll couldn't be started. Run Capri's installer again to put her files back.");
        result = 1;
    }
    if (host) host->Release();
    if (info) info->Release();
    if (meta) meta->Release();
    return (int)result;
}

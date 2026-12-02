// Capri-Setup.exe: takes Capri.exe and CapriCore.dll from Capri's latest GitHub release, checks both against that
// release's SHA256SUMS.txt (and Capri.exe against its one known hash), and runs her own installer from them, passing
// its command line on. Built once and kept as assets/starter/Capri-Setup.exe, so it never changes either.
#include <windows.h>
#include <winhttp.h>
#include <bcrypt.h>
#include <string>
#include <vector>
#pragma comment(lib, "winhttp.lib")
#pragma comment(lib, "bcrypt.lib")

static const wchar_t* Host = L"github.com";
static const wchar_t* Base = L"/lachydotmcg/capri-desktop/releases/latest/download/";
static const char* StarterSha = "c29d978a851b66e99535b4c3f6b468025b46f6a33047a30f3945fe84fcc76b22";

static HWND window, label;
static bool quiet;

static void Show(const wchar_t* text)
{
    if (label) SetWindowTextW(label, text);
}

static void Say(const wchar_t* what)
{
    if (!quiet) MessageBoxW(window, what, L"Capri couldn't install", MB_OK | MB_ICONERROR);
}

static bool Get(const wchar_t* name, std::vector<char>& body, size_t limit)
{
    body.clear();
    bool done = false;
    HINTERNET session = WinHttpOpen(L"Capri-Setup", WINHTTP_ACCESS_TYPE_DEFAULT_PROXY, WINHTTP_NO_PROXY_NAME, WINHTTP_NO_PROXY_BYPASS, 0);
    HINTERNET connection = session ? WinHttpConnect(session, Host, INTERNET_DEFAULT_HTTPS_PORT, 0) : nullptr;
    std::wstring path = std::wstring(Base) + name;
    HINTERNET request = connection ? WinHttpOpenRequest(connection, L"GET", path.c_str(), nullptr, WINHTTP_NO_REFERER, WINHTTP_DEFAULT_ACCEPT_TYPES, WINHTTP_FLAG_SECURE) : nullptr;
    if (request && WinHttpSendRequest(request, WINHTTP_NO_ADDITIONAL_HEADERS, 0, WINHTTP_NO_REQUEST_DATA, 0, 0, 0) && WinHttpReceiveResponse(request, nullptr))
    {
        DWORD status = 0, size = sizeof(status);
        WinHttpQueryHeaders(request, WINHTTP_QUERY_STATUS_CODE | WINHTTP_QUERY_FLAG_NUMBER, WINHTTP_HEADER_NAME_BY_INDEX, &status, &size, WINHTTP_NO_HEADER_INDEX);
        if (status == 200)
        {
            done = true;
            char buffer[65536];
            DWORD read = 0;
            while (WinHttpReadData(request, buffer, sizeof(buffer), &read) && read > 0)
            {
                body.insert(body.end(), buffer, buffer + read);
                if (body.size() > limit) { done = false; break; }
            }
        }
    }
    if (request) WinHttpCloseHandle(request);
    if (connection) WinHttpCloseHandle(connection);
    if (session) WinHttpCloseHandle(session);
    return done && !body.empty();
}

static std::string Sum(const std::vector<char>& data)
{
    BCRYPT_ALG_HANDLE algorithm = nullptr;
    BCRYPT_HASH_HANDLE hash = nullptr;
    unsigned char digest[32] = {};
    std::string text;
    if (BCryptOpenAlgorithmProvider(&algorithm, BCRYPT_SHA256_ALGORITHM, nullptr, 0) == 0 &&
        BCryptCreateHash(algorithm, &hash, nullptr, 0, nullptr, 0, 0) == 0 &&
        BCryptHashData(hash, (PUCHAR)data.data(), (ULONG)data.size(), 0) == 0 &&
        BCryptFinishHash(hash, digest, sizeof(digest), 0) == 0)
    {
        static const char* hex = "0123456789abcdef";
        for (unsigned char b : digest) { text += hex[b >> 4]; text += hex[b & 15]; }
    }
    if (hash) BCryptDestroyHash(hash);
    if (algorithm) BCryptCloseAlgorithmProvider(algorithm, 0);
    return text;
}

// The hash SHA256SUMS.txt gives a file: "hash  name" or "hash *name", lowercased; empty when it isn't there once.
static std::string Listed(const std::vector<char>& sums, const char* name)
{
    std::string all(sums.begin(), sums.end()), found;
    size_t at = 0;
    while (at < all.size())
    {
        size_t end = all.find('\n', at);
        std::string line = all.substr(at, end == std::string::npos ? std::string::npos : end - at);
        at = end == std::string::npos ? all.size() : end + 1;
        if (!line.empty() && line.back() == '\r') line.pop_back();
        if (line.size() < 66) continue;
        std::string hash = line.substr(0, 64), rest = line.substr(64);
        size_t start = rest.find_first_not_of(" \t");
        if (start == std::string::npos || start == 0) continue;
        rest = rest.substr(start);
        if (!rest.empty() && rest[0] == '*') rest = rest.substr(1);
        if (rest != name) continue;
        if (!found.empty()) return std::string();
        for (char& c : hash) c = (char)tolower((unsigned char)c);
        found = hash;
    }
    return found;
}

static bool Write(const std::wstring& path, const std::vector<char>& data)
{
    HANDLE file = CreateFileW(path.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (file == INVALID_HANDLE_VALUE) return false;
    DWORD written = 0;
    bool done = WriteFile(file, data.data(), (DWORD)data.size(), &written, nullptr) && written == data.size();
    CloseHandle(file);
    return done;
}

static DWORD WINAPI Work(LPVOID)
{
    DWORD result = 1;
    std::vector<char> sums, starter, core;
    Show(L"Getting Capri...");
    if (!Get(L"SHA256SUMS.txt", sums, 1 << 20) || !Get(L"Capri.exe", starter, 16 << 20) || !Get(L"CapriCore.dll", core, 512u << 20))
        Say(L"Capri's files couldn't be downloaded. Check your connection, then run this again.");
    else if (Sum(starter) != StarterSha || Sum(starter) != Listed(sums, "Capri.exe") || Sum(core) != Listed(sums, "CapriCore.dll"))
        Say(L"Capri's files didn't match their checksums, so they weren't run. Try again later.");
    else
    {
        wchar_t temp[MAX_PATH];
        DWORD length = GetTempPathW(MAX_PATH, temp);
        std::wstring folder = std::wstring(temp, length) + L"Capri-Setup-" + std::to_wstring(GetCurrentProcessId());
        CreateDirectoryW(folder.c_str(), nullptr);
        std::wstring setup = folder + L"\\Capri-Setup.exe", library = folder + L"\\CapriCore.dll";
        if (!Write(setup, starter) || !Write(library, core)) Say(L"Capri's files couldn't be saved to your temp folder.");
        else
        {
            // Her installer, with this command line's arguments.
            const wchar_t* given = GetCommandLineW();
            bool inQuote = false;
            while (*given && (inQuote || (*given != L' ' && *given != L'\t'))) { if (*given == L'"') inQuote = !inQuote; given++; }
            std::wstring command = L"\"" + setup + L"\"" + given;
            STARTUPINFOW start = { sizeof(start) };
            PROCESS_INFORMATION process = {};
            if (!CreateProcessW(setup.c_str(), &command[0], nullptr, nullptr, FALSE, 0, nullptr, folder.c_str(), &start, &process)) Say(L"Capri's installer couldn't start.");
            else
            {
                if (window) ShowWindow(window, SW_HIDE);
                WaitForSingleObject(process.hProcess, INFINITE);
                GetExitCodeProcess(process.hProcess, &result);
                CloseHandle(process.hThread);
                CloseHandle(process.hProcess);
            }
        }
        DeleteFileW(setup.c_str());
        DeleteFileW(library.c_str());
        RemoveDirectoryW(folder.c_str());
    }
    if (window) PostMessageW(window, WM_CLOSE, 0, 0);
    return result;
}

static LRESULT CALLBACK Proc(HWND hwnd, UINT message, WPARAM wParam, LPARAM lParam)
{
    if (message == WM_DESTROY) { PostQuitMessage(0); return 0; }
    return DefWindowProcW(hwnd, message, wParam, lParam);
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE, PWSTR line, int)
{
    quiet = wcsstr(line, L"--silent") != nullptr || wcsstr(line, L"--package") != nullptr || wcsstr(line, L"--update") != nullptr;
    if (!quiet)
    {
        WNDCLASSW kind = {};
        kind.lpfnWndProc = Proc;
        kind.hInstance = instance;
        kind.hIcon = LoadIconW(instance, MAKEINTRESOURCEW(1));
        kind.hCursor = LoadCursorW(nullptr, IDC_ARROW);
        kind.hbrBackground = (HBRUSH)(COLOR_WINDOW + 1);
        kind.lpszClassName = L"CapriSetup";
        RegisterClassW(&kind);
        window = CreateWindowExW(0, L"CapriSetup", L"Capri", WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU, CW_USEDEFAULT, CW_USEDEFAULT, 360, 120, nullptr, nullptr, instance, nullptr);
        label = CreateWindowExW(0, L"STATIC", L"", WS_CHILD | WS_VISIBLE | SS_CENTER, 10, 28, 324, 24, window, nullptr, instance, nullptr);
        ShowWindow(window, SW_SHOW);
    }
    HANDLE worker = CreateThread(nullptr, 0, Work, nullptr, 0, nullptr);
    if (!worker) return 1;
    if (!quiet)
    {
        MSG message;
        while (GetMessageW(&message, nullptr, 0, 0) > 0) { TranslateMessage(&message); DispatchMessageW(&message); }
    }
    WaitForSingleObject(worker, INFINITE);
    DWORD result = 1;
    GetExitCodeThread(worker, &result);
    CloseHandle(worker);
    return (int)result;
}

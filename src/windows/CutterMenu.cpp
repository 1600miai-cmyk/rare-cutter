#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shobjidl.h>
#include <shlwapi.h>
#include <shellapi.h>
#include <new>
#include <strsafe.h>

static const CLSID commandId={0x52aa6c8d,0x907f,0x4c4b,{0x88,0x41,0x17,0x87,0x33,0x10,0x40,0x59}};
static LONG objects=0;

static HRESULT Launch(PCWSTR file){
 wchar_t exe[MAX_PATH*4];
 DWORD bytes=sizeof(exe);
 LONG error=RegGetValueW(HKEY_CURRENT_USER,L"Software\\RareCut\\Explorer",L"Executable",RRF_RT_REG_SZ,nullptr,exe,&bytes);
 if(error!=ERROR_SUCCESS)return HRESULT_FROM_WIN32(error);
 wchar_t args[32768]={};
 if(file && FAILED(StringCchPrintfW(args,32768,L"\"%ls\"",file)))return E_INVALIDARG;
 SHELLEXECUTEINFOW execution={sizeof(execution)};
 execution.lpFile=exe;
 execution.lpParameters=file ? args : nullptr;
 execution.nShow=SW_SHOWNORMAL;
 return ShellExecuteExW(&execution) ? S_OK : HRESULT_FROM_WIN32(GetLastError());
}

class Command final : public IExplorerCommand {
 ULONG refs=1;
public:
 Command(){InterlockedIncrement(&objects);}
 ~Command(){InterlockedDecrement(&objects);}
 HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid,void** result) override {
  if(!result)return E_POINTER;
  *result=nullptr;
  if(iid!=IID_IUnknown && iid!=__uuidof(IExplorerCommand))return E_NOINTERFACE;
  *result=static_cast<IExplorerCommand*>(this);
  AddRef();
  return S_OK;
 }
 ULONG STDMETHODCALLTYPE AddRef() override{return InterlockedIncrement(&refs);}
 ULONG STDMETHODCALLTYPE Release() override{auto n=InterlockedDecrement(&refs);if(!n)delete this;return n;}
 HRESULT STDMETHODCALLTYPE GetTitle(IShellItemArray*,LPWSTR* title) override{return SHStrDupW(L"Trim with Rare Cutter",title);}
 HRESULT STDMETHODCALLTYPE GetIcon(IShellItemArray*,LPWSTR* icon) override{
  if(!icon)return E_POINTER;
  *icon=nullptr;
  HMODULE module=nullptr;
  if(!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS|GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                        reinterpret_cast<PCWSTR>(&commandId),&module))return HRESULT_FROM_WIN32(GetLastError());
  wchar_t location[MAX_PATH*4];
  DWORD length=GetModuleFileNameW(module,location,ARRAYSIZE(location));
  if(!length)return HRESULT_FROM_WIN32(GetLastError());
  if(length>=ARRAYSIZE(location))return HRESULT_FROM_WIN32(ERROR_INSUFFICIENT_BUFFER);
  PathRemoveFileSpecW(location);
  HRESULT result=StringCchCatW(location,ARRAYSIZE(location),L"\\Assets\\RareCutter.ico");
  return FAILED(result) ? result : SHStrDupW(location,icon);
 }
 HRESULT STDMETHODCALLTYPE GetToolTip(IShellItemArray*,LPWSTR* tip) override{*tip=nullptr;return E_NOTIMPL;}
 HRESULT STDMETHODCALLTYPE GetCanonicalName(GUID* id) override{*id=commandId;return S_OK;}
 HRESULT STDMETHODCALLTYPE GetState(IShellItemArray* items,BOOL,EXPCMDSTATE* state) override{
  DWORD count=0;
  *state=(items && SUCCEEDED(items->GetCount(&count)) && count==1) ? ECS_ENABLED : ECS_HIDDEN;
  if(*state!=ECS_ENABLED)return S_OK;
  IShellItem* item=nullptr;
  PWSTR file=nullptr;
  *state=ECS_HIDDEN;
  if(SUCCEEDED(items->GetItemAt(0,&item))){
   if(SUCCEEDED(item->GetDisplayName(SIGDN_FILESYSPATH,&file))){
    PCWSTR extension=PathFindExtensionW(file);
    if(!_wcsicmp(extension,L".mp4") || !_wcsicmp(extension,L".mkv") ||
       !_wcsicmp(extension,L".mov") || !_wcsicmp(extension,L".m4v"))*state=ECS_ENABLED;
    CoTaskMemFree(file);
   }
   item->Release();
  }
  return S_OK;
 }
 HRESULT STDMETHODCALLTYPE Invoke(IShellItemArray* items,IBindCtx*) override{
  if(!items)return E_INVALIDARG;
  IShellItem* item=nullptr;
  HRESULT result=items->GetItemAt(0,&item);
  if(FAILED(result))return result;
  PWSTR file=nullptr;
  result=item->GetDisplayName(SIGDN_FILESYSPATH,&file);
  item->Release();
  if(SUCCEEDED(result)){
   result=Launch(file);
   CoTaskMemFree(file);
  }
  return result;
 }
 HRESULT STDMETHODCALLTYPE GetFlags(EXPCMDFLAGS* flags) override{*flags=ECF_DEFAULT;return S_OK;}
 HRESULT STDMETHODCALLTYPE EnumSubCommands(IEnumExplorerCommand** commands) override{*commands=nullptr;return E_NOTIMPL;}
};

class Factory final : public IClassFactory {
 ULONG refs=1;
public:
 Factory(){InterlockedIncrement(&objects);}
 ~Factory(){InterlockedDecrement(&objects);}
 HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid,void** result) override{
  if(!result)return E_POINTER;
  *result=nullptr;
  if(iid!=IID_IUnknown && iid!=IID_IClassFactory)return E_NOINTERFACE;
  *result=static_cast<IClassFactory*>(this);
  AddRef();
  return S_OK;
 }
 ULONG STDMETHODCALLTYPE AddRef() override{return InterlockedIncrement(&refs);}
 ULONG STDMETHODCALLTYPE Release() override{auto n=InterlockedDecrement(&refs);if(!n)delete this;return n;}
 HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer,REFIID iid,void** result) override{
  if(outer)return CLASS_E_NOAGGREGATION;
  auto command=new(std::nothrow) Command();
  if(!command)return E_OUTOFMEMORY;
  HRESULT status=command->QueryInterface(iid,result);
  command->Release();
  return status;
 }
 HRESULT STDMETHODCALLTYPE LockServer(BOOL lock) override{
  if(lock)InterlockedIncrement(&objects);else InterlockedDecrement(&objects);
  return S_OK;
 }
};

extern "C" __declspec(dllexport) HRESULT WINAPI DllCanUnloadNow(){return objects ? S_FALSE : S_OK;}
extern "C" __declspec(dllexport) HRESULT WINAPI DllGetClassObject(REFCLSID id,REFIID iid,void** result){
 if(id!=commandId)return CLASS_E_CLASSNOTAVAILABLE;
 auto factory=new(std::nothrow) Factory();
 if(!factory)return E_OUTOFMEMORY;
 HRESULT status=factory->QueryInterface(iid,result);
 factory->Release();
 return status;
}
int WINAPI WinMain(HINSTANCE,HINSTANCE,LPSTR,int){return FAILED(Launch(nullptr));}



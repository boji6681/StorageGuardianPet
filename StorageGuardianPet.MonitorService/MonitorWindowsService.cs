using System.ServiceProcess;
using StorageGuardianPet.Core.Services;

namespace StorageGuardianPet.MonitorService;

internal sealed class MonitorWindowsService : ServiceBase
{
    private readonly PortableStorageLayout _storageLayout;
    private MonitorRuntime? _runtime;

    public MonitorWindowsService(PortableStorageLayout storageLayout)
    {
        _storageLayout = storageLayout;
        ServiceName = "StorageGuardianPetMonitor";
        CanStop = true;
        CanShutdown = true;
        AutoLog = false;
    }

    protected override void OnStart(string[] args)
    {
        _runtime = new MonitorRuntime(_storageLayout.DatabasePath);
        _runtime.StartAsync().GetAwaiter().GetResult();
    }

    protected override void OnStop() => StopRuntime();

    protected override void OnShutdown() => StopRuntime();

    private void StopRuntime()
    {
        var runtime = Interlocked.Exchange(ref _runtime, null);
        if (runtime is null)
        {
            return;
        }

        runtime.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}

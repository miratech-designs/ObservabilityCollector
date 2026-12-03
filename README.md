# Observability Collector

A lightweight observability solution for Windows Server console applications running under Visual Cron. Aggregates progress, logs, and metrics from distributed console apps into a centralized collector with web and SSH TUI monitoring interfaces.

## Features

- **HTTP/REST API** - Kestrel-hosted collector receiving observability data
- **Web Dashboard** - Real-time monitoring via vanilla JS web interface
- **SSH TUI** - Terminal UI for remote monitoring over SSH
- **In-Memory Storage** - Lock-free ring buffers for bounded history
- **Native .NET 10** - No third-party dashboards or dependencies
- **Plugin Architecture** - Clean separation via `IObservabilityStore` interface

## Architecture

```
┌─────────────────────────────────────────────────────────────────────┐
│                    OBSERVABILITY COLLECTOR                          │
│  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐              │
│  │  HTTP API    │  │  SignalR Hub │  │  SSH/TUI     │              │
│  │  (REST)      │  │  (Real-time) │  │  Server      │              │
│  └──────┬───────┘  └──────┬───────┘  └──────┬───────┘              │
│         │                 │                 │                      │
│         └─────────────────┼─────────────────┘                      │
│                           ▼                                        │
│              ┌────────────────────────┐                            │
│              │  In-Memory State Store │                            │
│              │  (Ring buffers per app)│                            │
│              └────────────────────────┘                            │
└─────────────────────────────────────────────────────────────────────┘
                            ▲
                            │ HTTP POST /api/observability
          ┌─────────────────┼─────────────────┐
          ▼                 ▼                 ▼
    ┌─────────┐       ┌─────────┐       ┌─────────┐
    │ App #1  │       │ App #2  │       │ App #N  │
    │ Console │       │ Console │       │ Console │
    │ (Visual │       │ (Visual │       │ (Visual │
    │  Cron)  │       │  Cron)  │       │  Cron)  │
    └─────────┘       └─────────┘       └─────────┘
```

## Solution Structure

```
ObservabilityCollector/
├── src/
│   ├── ObservabilityCollector.Contracts/     # Shared DTOs, interfaces
│   ├── ObservabilityCollector.Core/            # In-memory ring buffer store
│   ├── ObservabilityCollector.Api/             # HTTP API, SignalR (library)
│   ├── ObservabilityCollector.Tui/             # SSH TUI server
│   ├── ObservabilityCollector.Client/          # Library for console apps
│   └── ObservabilityCollector.Host/              # Entry point
├── tests/
│   ├── ObservabilityCollector.Contracts.Tests/
│   ├── ObservabilityCollector.Core.Tests/
│   ├── ObservabilityCollector.Api.Tests/
│   └── ObservabilityCollector.Client.Tests/
├── ObservabilityCollector.slnx
└── README.md
```

## Quick Start

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Windows Server (for Visual Cron integration)

### Building

```bash
dotnet build --configuration Release
```

### Running the Collector

```bash
# Start the collector (default port 5000)
dotnet run --project src/ObservabilityCollector.Host

# Or as a Windows Service
sc.exe create ObservabilityCollector binPath= "C:\path\to\ObservabilityCollector.Host.exe" start= auto
sc.exe start ObservabilityCollector
```

### Web Dashboard

Open `http://localhost:5000` in a browser. The dashboard provides:
- Live app list with status indicators
- Process details with progress bars
- Real-time updates via SignalR

### SSH TUI

```bash
ssh -p 2222 user@localhost
```

## Integrating Console Applications

Add the `ObservabilityCollector.Client` package to your console applications:

```bash
dotnet add package ObservabilityCollector.Client
```

Or reference the project directly:

```xml
<ItemGroup>
  <ProjectReference Include="..\ObservabilityCollector.Client\ObservabilityCollector.Client.csproj" />
</ItemGroup>
```

### Basic Usage

```csharp
using ObservabilityCollector.Client;

// Create client (reads OBSERVABILITY_COLLECTOR_URL env var)
var client = ObservabilityClient.CreateDefault();

// Report progress
client.ReportProgress(
    processId: "import-customers",
    processName: "Customer Import",
    percent: 75.5,
    step: "Processing batch 75/100"
);

// Send structured logs
client.Log(LogLevel.Information, "Processed 1000 records");
client.Log(LogLevel.Error, "Failed to import record 12345", exception: ex);

// Emit metrics
client.Metric("customers.imported", 1000, MetricType.Counter);

// Clean shutdown
await client.DisposeAsync();
```

### Environment Variables

| Variable | Description | Default |
|----------|-------------|---------|
| `OBSERVABILITY_COLLECTOR_URL` | Collector endpoint URL | `http://localhost:5000` |
| `OBSERVABILITY_APP_NAME` | Application name | Assembly name |
| `ENABLE_SSH` | Enable SSH TUI server | `false` |

### Configuration (appsettings.json)

```json
{
  "Observability": {
    "Api": {
      "Port": 5000
    },
    "Tui": {
      "Enabled": true,
      "Port": 2222
    },
    "Store": {
      "MaxLogsPerApp": 10000,
      "HeartbeatTimeout": "00:05:00"
    }
  }
}
```

## API Reference

### POST /api/observability

Submit a batch of observability data.

**Request Body:**
```json
{
  "app": {
    "appId": "SERVER01-12345",
    "appName": "CustomerImporter",
    "machineName": "SERVER01"
  },
  "progress": [
    {
      "processId": "import-customers",
      "processName": "Customer Import",
      "percentComplete": 75.5,
      "currentStep": "Processing batch 75/100",
      "status": "Running",
      "timestamp": "2024-01-15T10:30:00Z"
    }
  ],
  "logs": [
    {
      "processId": "import-customers",
      "level": "Information",
      "message": "Processing batch 75/100",
      "timestamp": "2024-01-15T10:30:00Z"
    }
  ],
  "metrics": [
    {
      "processId": "import-customers",
      "metricName": "customers.processed",
      "value": 7500,
      "type": "Counter",
      "timestamp": "2024-01-15T10:30:00Z"
    }
  ],
  "clientTimestamp": "2024-01-15T10:30:00Z"
}
```

### GET Endpoints

| Endpoint | Description |
|----------|-------------|
| `GET /api/apps` | List all monitored applications |
| `GET /api/apps/{appId}` | Get app summary |
| `GET /api/apps/{appId}/processes/{processId}` | Get process details |
| `GET /api/apps/{appId}/logs?count=100&processId=xxx` | Get recent logs |
| `GET /api/apps/{appId}/metrics/{metricName}?window=5m` | Get metric history |
| `GET /hub` | SignalR hub endpoint |
| `GET /health` | Health check |

## Data Models

### Core Types

- `AppIdentity` - Unique identifier for a monitored app
- `ObservabilityBatch` - Container for progress, logs, and metrics
- `ProgressUpdate` - Process status update
- `LogEntry` - Structured log entry
- `MetricSample` - Metric counter/gauge value

### Status Enums

```csharp
public enum ProgressStatus
{
    Unknown,    // Not started or unknown
    Running,    // Currently executing
    Completed,  // Finished successfully
    Failed,     // Errored
    Cancelled   // User/system cancelled
}
```

## Development

### Project Structure

- **Contracts** - DTOs and interfaces (shared with client)
- **Core** - Ring buffer implementation, state management
- **Api** - HTTP endpoints, SignalR hub (library)
- **Tui** - SSH server, terminal UI components
- **Client** - Buffered HTTP sender with retry logic
- **Host** - Application entry point, DI composition

### Testing

```bash
dotnet test
```

### Debugging

Start with verbose logging:
```bash
dotnet run --project src/ObservabilityCollector.Host -- --verbosity detailed
```

## Deployment

### Windows Service

```powershell
# Install
sc.exe create ObservabilityCollector binPath= "C:\Observability\ObservabilityCollector.Host.exe" start= auto

# Configure to run as appropriate user
sc.exe config ObservabilityCollector obj= ".\ServiceUser" password= "password"

# Restart
sc.exe stop ObservabilityCollector
sc.exe start ObservabilityCollector
```

### Docker

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 5000 5001 2222

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/ObservabilityCollector.Host -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ObservabilityCollector.Host.dll"]
```

## Roadmap

- [x] Core API and data models
- [x] HTTP REST endpoints
- [x] SignalR real-time updates
- [x] Web dashboard (vanilla JS)
- [ ] SSH TUI implementation
- [ ] Periodic persistence to disk
- [ ] Rate limiting for high-volume clients
- [ ] Authentication/authorization (future)

## License

MIT - See LICENSE file for details.

## Co-Authored-By

Claude Code &lt;noreply@anthropic.com&gt;
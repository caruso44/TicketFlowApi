# TicketFlowApi

A C# ASP.NET Core API for managing support tickets with authentication, CRUD operations, background workers, and queue-based processing.


## Requirements

Before running the project, make sure you have installed:

- .NET SDK
- PostgreSQL
- VS Code or another IDE
- C# Dev Kit extension for VS Code

Check if .NET is installed:

```bash
dotnet --version
```

## How to Run

Clone the repository:

```bash
git clone <repository-url>
cd TicketFlowApi
```

Go to the API project folder:

```bash
cd src
```

Restore the project dependencies:

```bash
dotnet restore
```

Build the project:

```bash
dotnet build
```

Run the API:

```bash
dotnet run
```

The API will start and show something similar to:

```bash
Now listening on: https://localhost:xxxx
Now listening on: http://localhost:xxxx
```

Open the displayed URL in your browser.
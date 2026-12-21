
# SupportPilot

**A Real-Time Customer Support and Ticket Management System**

SupportPilot is a full-stack customer support platform built with **.NET 10, React, and TypeScript**. It enables customers to create and manage support tickets while support agents and administrators handle ticket assignment, analysis, and resolution.

The project focuses on clean architecture, secure authentication, asynchronous messaging, real-time communication, and automated testing.

---

## Features

### Authentication & Security
- JWT-based authentication.
- Access and refresh token management.
- Secure HttpOnly authentication cookies.
- Role-based authorization (Customer, Support Agent, Admin).
- CSRF protection for cookie-based authentication.
- Access token revocation and blacklist management with Redis.
- Global exception handling with standardized Problem Details responses.

### Ticket Management
- Create and update support tickets.
- View and filter tickets.
- Search and pagination.
- Assign tickets to support agents and departments.
- Analyze tickets by category and priority.
- Manage ticket status and resolution workflow.

### Real-Time Notifications
- SignalR-based real-time communication.
- Notifications for ticket creation and assignment.
- Role-based and user-specific notification groups.
- Automatic reconnection support on the frontend.

### Asynchronous Messaging
- RabbitMQ-based event publishing and consumption.
- Ticket-created event processing.
- Retry queue and Dead Letter Queue (DLQ).
- Manual message acknowledgment.
- Redis-based idempotency mechanism.

### Infrastructure & Monitoring
- SQL Server database.
- Redis for caching, token revocation, and idempotency.
- RabbitMQ for asynchronous messaging.
- Health checks for SQL Server, Redis, and RabbitMQ.
- Docker Compose for frontend and infrastructure services.

---

## Technology Stack

| Category | Technologies |
|---|---|
| Backend | C#, .NET 10, ASP.NET Core Web API |
| Architecture | Clean Architecture, Dependency Injection |
| ORM | Entity Framework Core |
| Database | Microsoft SQL Server |
| Authentication | JWT, Refresh Tokens, HttpOnly Cookies |
| Caching | Redis |
| Messaging | RabbitMQ |
| Real-Time | SignalR |
| Frontend | React, TypeScript, Vite |
| Styling | CSS |
| Web Server | Nginx |
| Containerization | Docker, Docker Compose |
| Testing | xUnit, Moq, NSubstitute, SQLite |
| CI | GitHub Actions |

---

### Communication Flow

- **REST API:** Handles authentication and ticket management operations.
- **RabbitMQ:** Handles asynchronous ticket events.
- **Worker Service:** Consumes and processes background messages.
- **Redis:** Supports token revocation and idempotency.
- **SignalR:** Delivers real-time notifications to connected clients.

---

## Ticket Workflow

```text
Customer
   |
   v
Create Ticket
   |
   v
Pending
   |
   v
Ticket Analysis
   |
   v
Open
   |
   v
In Progress
   |
   v
Resolved
   |
   v
Closed
```

Administrators can assign tickets to support agents and departments. Agents can analyze tickets, update their status, and resolve them.

---

## Getting Started

### Prerequisites

- .NET 10 SDK
- Node.js 22+
- Microsoft SQL Server
- Docker Desktop
- Redis
- RabbitMQ

### 1. Clone the Repository

```bash
git clone https://github.com/ayilmz0/SupportPilot.git
cd SupportPilot
```

### 2. Configure Backend Settings

Configure the required settings using .NET User Secrets or environment variables.

Required configuration sections:

- `ConnectionStrings:DefaultConnection`
- `Redis:ConnectionString`
- `RabbitMq:Host`
- `RabbitMq:Port`
- `RabbitMq:UserName`
- `RabbitMq:Password`
- `Jwt:Secret`
- `Jwt:Issuer`
- `Jwt:Audience`
- `Security:AllowedOrigins`

Do not commit secrets or production credentials to source control.

### 3. Start Infrastructure Services

```bash
docker compose up -d redis rabbitmq
```

### 4. Run Database Migrations

Apply the existing Entity Framework Core migrations using the appropriate startup project and configuration.

### 5. Run the Backend API

```bash
dotnet run --project SupportPilot.WebAPI
```

The API is configured to run locally at:

```text
http://localhost:5050
```

Swagger is available in the Development environment.

### 6. Run the Worker

In a separate terminal:

```bash
dotnet run --project SupportPilot.Worker
```

### 7. Run the Frontend

```bash
cd supportpilot.frontend
npm install
npm run dev
```

For the Docker-based frontend:

```bash
docker compose up -d --build frontend
```

The Docker frontend is available at:

```text
http://localhost:8080
```

---

## Testing

The project includes unit and integration tests using xUnit.

Test coverage includes:

- Authentication and authorization.
- Cookie authentication.
- CSRF protection.
- Ticket creation and management.
- Ticket assignment and role restrictions.
- Redis service behavior.
- Infrastructure and dependency injection.

Run all backend tests:

```bash
dotnet test SupportPilot.Tests/SupportPilot.Tests.csproj
```

Run tests in Release configuration:

```bash
dotnet test SupportPilot.Tests/SupportPilot.Tests.csproj --configuration Release
```

---

## Continuous Integration

SupportPilot uses **GitHub Actions** to automate backend and frontend validation.

The CI workflow runs on pushes and pull requests targeting the `master` branch.

### Backend Pipeline
- Restore .NET dependencies.
- Build the backend in Release configuration.
- Start a Redis service for integration tests.
- Execute automated tests.

### Frontend Pipeline
- Set up Node.js.
- Install dependencies with `npm ci`.
- Build the React application.

---

## Security Considerations

- Secrets are supplied through configuration and environment variables.
- JWT signing keys are validated during application startup.
- Authentication cookies use HttpOnly settings.
- Cookie-based requests are protected with CSRF validation.
- Revoked access tokens are checked using Redis and persistent storage.
- API endpoints enforce role-based authorization.

---

## Project Goals

This project was developed to gain practical experience with:

- Building maintainable backend applications using Clean Architecture.
- Designing RESTful APIs with ASP.NET Core.
- Implementing authentication and authorization.
- Integrating Redis and RabbitMQ.
- Building real-time applications with SignalR.
- Developing a React and TypeScript frontend.
- Writing automated unit and integration tests.
- Implementing CI pipelines with GitHub Actions.
- Working with Docker-based development environments.

---

## Author

**Abdullah Yılmaz**

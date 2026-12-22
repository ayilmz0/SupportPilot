# SupportPilot

**An AI-Powered, Real-Time Customer Support and Ticket Management System**

SupportPilot is a full-stack customer support platform built with **.NET 10, React, and TypeScript**. It enables customers to create and manage support tickets while support agents and administrators handle ticket analysis, assignment, and resolution.

The platform combines **AI-powered ticket analysis**, asynchronous event processing, real-time notifications, and secure authentication to provide an extensible customer support solution.

The project focuses on Clean Architecture, domain-driven design principles, secure authentication, distributed messaging, real-time communication, and automated testing.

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
- Configuration validation and secure secret management.

### Ticket Management
- Create and update support tickets.
- View, search, and filter tickets.
- Pagination support.
- Assign tickets to support agents and departments.
- Department-aware agent assignment using many-to-many relationships.
- Analyze tickets by category and priority.
- Manage ticket status and resolution workflow.
- Human review filtering for administrators.
- Role-based ticket operations.

### AI-Powered Ticket Analysis
- OpenRouter API integration for AI-powered ticket analysis.
- Automatic ticket category classification.
- Automatic priority detection.
- AI-based department recommendation.
- Confidence score evaluation.
- Automatic assignment to eligible support agents.
- Least-loaded agent selection within the recommended department.
- Configurable minimum confidence threshold.
- Human review workflow when AI confidence is insufficient or automatic assignment is not possible.
- Persistent human review status stored in the database.

### Real-Time Notifications
- SignalR-based real-time communication.
- Notifications for ticket creation and assignment.
- Role-based and user-specific notification groups.
- Automatic reconnection support on the frontend.
- Authenticated real-time connections.

### Asynchronous Messaging
- RabbitMQ-based event publishing and consumption.
- Ticket-created event processing.
- Dedicated main, retry, and Dead Letter Queues (DLQ).
- Delayed retry mechanism.
- Manual message acknowledgment.
- Redis-based idempotency mechanism.
- Background event processing through a dedicated Worker Service.

### Infrastructure & Monitoring
- SQL Server database.
- Redis for token revocation and idempotency.
- RabbitMQ for asynchronous messaging.
- Health checks for SQL Server, Redis, and RabbitMQ.
- Docker Compose for frontend and infrastructure services.
- Nginx reverse proxy for frontend API communication.

---

## Technology Stack

| Category | Technologies |
|---|---|
| Backend | C#, .NET 10, ASP.NET Core Web API |
| Architecture | Clean Architecture, Dependency Injection |
| ORM | Entity Framework Core |
| Database | Microsoft SQL Server |
| Authentication | JWT, Refresh Tokens, HttpOnly Cookies |
| AI Integration | OpenRouter API |
| Caching & State | Redis |
| Messaging | RabbitMQ |
| Real-Time | SignalR |
| Background Processing | .NET Worker Service |
| Frontend | React, TypeScript, Vite |
| Styling | CSS |
| Web Server | Nginx |
| Containerization | Docker, Docker Compose |
| Testing | xUnit, Moq, NSubstitute, SQLite |
| CI | GitHub Actions |

---

## Architecture Overview

SupportPilot follows Clean Architecture principles and separates responsibilities into distinct layers.

- **Core:** Domain entities, enums, and business rules.
- **Application:** Use cases, business workflows, abstractions, and application services.
- **Infrastructure:** Database access, Redis, RabbitMQ, and external service integrations.
- **WebAPI:** HTTP endpoints, authentication, authorization, and SignalR hubs.
- **Worker:** Background message consumption and AI-powered ticket processing.
- **Frontend:** React-based user interface.

### Communication Flow

- **REST API:** Handles authentication and ticket management operations.
- **RabbitMQ:** Transports asynchronous ticket events.
- **Worker Service:** Consumes ticket events and coordinates AI analysis and automatic assignment.
- **OpenRouter:** Provides AI-powered ticket classification and recommendations.
- **Redis:** Supports token revocation and message idempotency.
- **SignalR:** Delivers real-time notifications to connected clients.
- **SQL Server:** Persists application data and ticket workflow state.

---

## AI Ticket Processing Workflow

When a customer creates a ticket, the system publishes a ticket-created event to RabbitMQ. The Worker Service consumes the event and coordinates the AI analysis workflow.

```text
Customer
   |
   v
Create Ticket
   |
   v
Publish TicketCreatedEvent
   |
   v
RabbitMQ
   |
   v
Worker Service
   |
   v
AI Ticket Analysis
   |
   +----------------------------+
   |                            |
   v                            v
High Confidence           Low Confidence
   |                            |
   v                            v
Determine Category        Mark for Human Review
Priority & Department           |
   |                            v
   v                       Admin Review
Select Eligible Agent
   |
   v
Assign Ticket
   |
   v
Notify Users via SignalR
```

The AI analysis evaluates the ticket and returns:

- Recommended category.
- Recommended priority.
- Recommended department.
- Confidence score.
- Explanation for the recommendation.

The system compares the confidence score against a configurable minimum threshold.

When confidence is sufficient, the system selects an eligible agent belonging to the recommended department. Agent selection considers the current assignment workload.

When confidence is below the threshold, no eligible agent is available, or automatic assignment cannot be completed, the ticket is marked as requiring human review.

Administrators can identify and filter tickets requiring manual intervention.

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
AI Analysis
   |
   +---------------------------+
   |                           |
   v                           v
Automatic Assignment      Human Review
   |                           |
   v                           v
Open                     Admin Intervention
   |                           |
   +-------------+-------------+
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

Administrators can manually assign tickets to eligible support agents and departments.

Support agents can analyze tickets, update their status, and resolve assigned tickets.

---

## Getting Started

### Prerequisites

- .NET 10 SDK
- Node.js 22+
- Microsoft SQL Server
- Docker Desktop
- Redis
- RabbitMQ
- OpenRouter API key for AI-powered ticket processing

### 1. Clone the Repository

```bash
git clone https://github.com/ayilmz0/SupportPilot.git
cd SupportPilot
```

### 2. Configure Backend Settings

Configure the required settings using .NET User Secrets or environment variables.

Required configuration sections include:

**Database**
- `ConnectionStrings:DefaultConnection`

**Redis**
- `Redis:ConnectionString`

**RabbitMQ**
- `RabbitMq:Host`
- `RabbitMq:Port`
- `RabbitMq:UserName`
- `RabbitMq:Password`

**JWT**
- `Jwt:Secret`
- `Jwt:Issuer`
- `Jwt:Audience`

**Security**
- `Security:AllowedOrigins`

**AI / OpenRouter**
- `OpenRouter:ApiKey`
- `OpenRouter:BaseUrl`
- `OpenRouter:Model`
- `OpenRouter:TimeoutSeconds`
- `OpenRouter:MinimumConfidence`

Use the configuration keys and values expected by the application.

Do not commit API keys, JWT secrets, passwords, or production credentials to source control.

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

The Worker requires valid Redis, RabbitMQ, and OpenRouter configuration.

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

The project includes automated unit and integration tests using xUnit.

Test coverage includes:

- Authentication and authorization.
- Cookie authentication and CSRF protection.
- Ticket creation and management.
- Ticket assignment and role restrictions.
- Department-aware assignment.
- AI analysis and automatic assignment workflows.
- Human review scenarios.
- Redis service behavior.
- Infrastructure and dependency injection.
- API integration scenarios.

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
- Install dependencies using `npm ci`.
- Build the React application.

---

## Security Considerations

- Secrets are supplied through configuration and environment variables.
- JWT signing keys are validated during application startup.
- Authentication cookies use HttpOnly settings.
- Cookie-based requests are protected with CSRF validation.
- Revoked access tokens are checked using Redis and persistent storage.
- API endpoints enforce role-based authorization.
- AI analysis uses a configurable confidence threshold.
- Human review prevents low-confidence AI recommendations from automatically assigning tickets.
- Agent assignment validates department membership.

---

## Project Goals

This project was developed to gain practical experience with:

- Building maintainable backend applications using Clean Architecture.
- Designing RESTful APIs with ASP.NET Core.
- Implementing authentication and authorization.
- Integrating AI services into backend applications.
- Building asynchronous systems using RabbitMQ.
- Using Redis for distributed state and idempotency.
- Developing real-time applications with SignalR.
- Building background processing systems with .NET Worker Services.
- Developing a React and TypeScript frontend.
- Writing automated unit and integration tests.
- Implementing CI pipelines with GitHub Actions.
- Working with Docker-based development environments.

---

## Author

**Abdullah Yılmaz**

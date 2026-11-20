---
status: accepted
---

# Microsoft Azure as the Phase 3 cloud platform

We will target Microsoft Azure (Container Apps, Blob Storage, and Service Bus / Azure SignalR) for Phase 3 synchronization and remote command delivery instead of AWS. Azure integrates natively with ASP.NET Core and SignalR, reducing boilerplate while teaching distributed cloud patterns in a cohesive .NET ecosystem.

## Considered Options

- **Microsoft Azure** (chosen): first-class .NET/SignalR support, Container Apps, Blob Storage, Service Bus.
- **AWS** (ECS, S3, SQS): viable alternative, deferred to avoid splitting focus across two cloud ecosystems during initial learning.

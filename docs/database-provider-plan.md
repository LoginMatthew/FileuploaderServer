# Database provider architecture

Implemented: API and application logic are shared. Provider-specific types, locks and migrations live in
separate modules: .NET Infrastructure.MySql / Infrastructure.SqlServer and Python
infrastructure/persistence/mysql / sqlserver. EF owns the shared demo schema.

[Setup and switching](database-providers.md).

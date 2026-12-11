# Contexto y Arquitectura del Proyecto

Eres un arquitecto de software senior. Ayúdame a desarrollar una aplicación web Full-Stack siguiendo estrictamente estas especificaciones:

## Estructura del Repositorio (Monorepo)
- `/backend`: API REST en C# (.NET 8/9/10).
- `/frontend`: Aplicación web en Angular (última versión) con Server-Side Rendering (SSR).

## Stack Tecnológico y Reglas del Backend (`/backend`)
- **Framework**: ASP.NET Core Web API (Controladores limpios con rutas `/api/v1/...`).
- **Autenticación**: ASP.NET Core Identity o autenticación propia con **JWT (Bearer Token)** y roles (`Admin`, `Cliente`).
- **Base de Datos**: Entity Framework Core.
  - Desarrollo local: **SQLite** (`Microsoft.EntityFrameworkCore.Sqlite`).
  - Producción (VPS): **PostgreSQL** (`Npgsql.EntityFrameworkCore.PostgreSQL`).
  - Configurar `Program.cs` para alternar el proveedor según `appsettings.json` o variables de entorno (`DatabaseProvider`).
- **Arquitectura**: Clean Architecture simplificada (Controllers, Services, Data/DbContext, DTOs).
- **Pagos**: Integración preparada para **Redsys** (firma HMAC SHA256, notificaciones webhook/IPN) y **PayPal** (REST API v2 / Orders).

## Stack Tecnológico y Reglas del Frontend (`/frontend`)
- **Framework**: Angular con Standalone Components, Signals, `@angular/common/http` (`withFetch()`) y SSR habilitado.
- **Compatibilidad SSR**: Nunca acceder directamente a `window`, `document` o `localStorage` sin comprobar antes `isPlatformBrowser(this.platformId)`.
- **Multilenguaje (i18n)**: Usar **Transloco (`@jsverse/transloco`)** con compatibilidad SSR.
  - Todos los textos visibles de la interfaz deben ir en `public/i18n/es.json` y `public/i18n/en.json`.
  - Utilizar el pipe `| transloco` o la directiva estructural `*transloco="let t"` en las plantillas HTML.
  - Nunca escribir textos estáticos directamente en los componentes.
- **Estilos**: Usar **TailwindCSS** con enfoque Mobile-First (`sm:`, `md:`, `lg:`). Diseños limpios, modernos y totalmente responsive. Evitar archivos SCSS complejos salvo para variables globales.

## Infraestructura y CI/CD
- **Contenedores**: El proyecto debe poder levantarse completo con `docker-compose.yml` en la raíz (servicios: `backend`, `frontend`, `db`, `caddy`).
- **CI/CD**: Workflows en `.github/workflows/` usando **GitHub Actions** para build, verificación y despliegue continuo al VPS mediante SSH.
- **Calidad de Portfolio**: Código bien estructurado, variables de entorno documentadas en `.env.example`, README profesional y endpoints documentados con OpenAPI nativo (`Microsoft.AspNetCore.OpenApi`) y **Scalar (`Scalar.AspNetCore`)** accesible en `/scalar/v1` (en lugar de Swashbuckle/Swagger).
## Modelo de Datos - Bloque 1: Catálogo e Impuestos

Todas las tablas de traducción siguen el patrón: `Id` (PK), `<Entidad>Id` (FK), `LanguageCode` (`string(5)`, requerido, ej: `"es"`, `"en"`).

- **`ProductCategories`**:
  - `Id` (`int`, PK, Required)
  - `UrlSlug` (`string(150)`, Required, Unique — para URLs amigables SEO)
  - `IsActive` (`bool`, Required, default `true`)
  - `DisplayOrder` (`int`, Required, default `0`)
  - Traducciones (`ProductCategoryTranslations`): `Name` (`string(100)`, Required), `Description` (`string(500)`, Required).

- **`VatRates`**:
  - `Id` (`int`, PK, Required)
  - `Percentage` (`decimal(5,2)`, Required — ej: `21.00`, `10.00`)
  - `IsDefault` (`bool`, Required, default `false`)
  - `IsActive` (`bool`, Required, default `true`)
  - Traducciones (`VatRateTranslations`): `Description` (`string(150)`, Required).

- **`SalesUnits`**:
  - `Id` (`int`, PK, Required)
  - `Code` (`string(20)`, Required, Unique — ej: `"BOX"`, `"M2"`, `"UNIT"`)
  - `IsActive` (`bool`, Required, default `true`)
  - Traducciones (`SalesUnitTranslations`): `Name` (`string(50)`, Required), `ShortName` (`string(15)`, Required — ej: `"cja."`, `"m²"`, `"ud."`).

- **`Products`**:
  - `Id` (`int`, PK, Required)
  - `Sku` (`string(50)`, Required, Unique)
  - `Upc` (`string(50)`, Nullable)
  - `Ean` (`string(50)`, Nullable)
  - `ExternalId` (`string(100)`, Nullable)
  - `UrlSlug` (`string(150)`, Required, Unique)
  - `Price` (`decimal(18,2)`, Required — precio B2C con IVA incluido)
  - `VatRateId` (`int`, FK -> `VatRates`, Required)
  - `ProductCategoryId` (`int`, FK -> `ProductCategories`, Required)
  - `SalesUnitId` (`int`, FK -> `SalesUnits`, Required)
  - `CoveragePerUnit` (`decimal(10,4)`, Nullable — m² que cubre cada unidad/caja, para calculadora de superficie)
  - `WeightKg` (`decimal(10,3)`, Nullable)
  - `LengthCm` (`decimal(10,2)`, Nullable)
  - `WidthCm` (`decimal(10,2)`, Nullable)
  - `HeightCm` (`decimal(10,2)`, Nullable)
  - `StockQuantity` (`int`, Required, default `0`)
  - `IsActive` (`bool`, Required, default `true`)
  - `CreatedAt` (`DateTime`, Required)
  - Traducciones (`ProductTranslations`): `Name` (`string(200)`, Required), `Description` (`string`, Required).

- **`ProductImages`** (Relación `1 : *` con `Products`):
  - `Id` (`int`, PK, Required)
  - `ProductId` (`int`, FK -> `Products`, Required)
  - `ImageUrl` (`string(500)`, Required)
  - `AltText` (`string(200)`, Nullable)
  - `IsMain` (`bool`, Required, default `false`)
  - `DisplayOrder` (`int`, Required, default `0`)


	
## Modelo de Datos - Bloque 2: Pedidos y Pagos (100% Guest Checkout)

Todas las ventas se realizan como invitado (sin tabla de clientes). Los datos fiscales y de envío quedan almacenados de forma inmutable en cada pedido.

- **`PaymentMethods`**:
  - `Id` (`int`, PK, Required)
  - `Code` (`string(20)`, Required, Unique — ej: `"REDSYS"`, `"PAYPAL"`)
  - `IsActive` (`bool`, Required, default `true`)
  - `DisplayOrder` (`int`, Required, default `0`)
  - Traducciones (`PaymentMethodTranslations`): `Name` (`string(100)`, Required), `Description` (`string(250)`, Nullable).

- - **Owned Types (Value Objects de EF Core en `OrderHeaders`)**: configurar `.Navigation(o => o.Invoice).IsRequired(false)` y `.Navigation(o => o.ContactAddress).IsRequired(false)` en `OnModelCreating` para que EF Core no lance errores si todos sus subcampos vienen nulos.
  - `FiscalContactInfo`: `FullNameOrCompany` (`string(150)`), `FirstName` (`string(100)`, Nullable), `LastName` (`string(100)`, Nullable), `VatNumber` (`string(30)`), `Email` (`string(150)`), `Email2` (`string(150)`, Nullable), `Phone` (`string(30)`), `Phone2` (`string(30)`, Nullable).
  - `AddressInfo`: `Street` (`string(200)`), `City` (`string(100)`), `PostalCode` (`string(20)`), `Province` (`string(100)`), `CountryCode` (`string(2)`, default `"ES"`).

- **`OrderHeaders`**:
  - `Id` (`int`, PK, Required)
  - `OrderNumber` (`string(10)`, Required, Unique — secuencial de 10 dígitos con ceros a la izquierda, ej. `"0000000001"`, compatible con Redsys)
  - `ExternalId` (`string(100)`, Nullable)
  - `ExternalId2` (`string(100)`, Nullable)
  - `OrderDate` (`DateTime`, Required)
  - `DeliveryDate` (`DateTime`, Nullable)
  - `OrderStatus` (`string(30)`, Required — `PendingPayment`, `Paid`, `Processing`, `Shipped`, `Delivered`, `Cancelled`)
  - `LanguageCode` (`string(5)`, Required — `"es"`, `"en"`)
  - `Customer` (`FiscalContactInfo`, Required — datos personales/fiscales del comprador)
  - `Invoice` (`FiscalContactInfo`, Nullable — datos fiscales alternativos si difieren del comprador)
  - `ContactAddress` (`AddressInfo`, Nullable)
  - `InvoiceAddress` (`AddressInfo`, Required)
  - `DeliveryAddress` (`AddressInfo`, Required)
  - `PaymentMethodId` (`int`, FK -> `PaymentMethods`, Required)
  - `PaymentTransactionId` (`string(100)`, Nullable)
  - `Currency` (`string(3)`, Required, default `"EUR"`)
  - `TotalNet` (`decimal(18,2)`, Required)
  - `TotalTax` (`decimal(18,2)`, Required)
  - `Total` (`decimal(18,2)`, Required)
  - `TotalWeightKg` (`decimal(10,3)`, Required, default `0`)
  - `TotalSizeM2` (`decimal(10,4)`, Required, default `0`)
  - `ShippingZoneId` (`int`, FK -> `ShippingZones`, Nullable)
  - `ShippingTotalNet` (`decimal(18,2)`, Required, default `0`)
  - `ShippingTotalTax` (`decimal(18,2)`, Required, default `0`)
  - `ShippingTotal` (`decimal(18,2)`, Required, default `0`)


- **`OrderDetails`** (Relación `1 : *` con `OrderHeaders`):
  - `Id` (`int`, PK, Required)
  - `OrderHeaderId` (`int`, FK -> `OrderHeaders`, Required)
  - `ProductId` (`int`, FK -> `Products`, Required)
  - `ProductSku` (`string(50)`, Required — snapshot del SKU)
  - `ProductName` (`string(200)`, Required — snapshot del nombre en el idioma del pedido)
  - `Quantity` (`int`, Required — número de cajas/unidades)
  - `UnitPrice` (`decimal(18,2)`, Required — precio unitario con IVA en el momento de compra)
  - `TaxPercentage` (`decimal(5,2)`, Required)
  - `TotalNet` (`decimal(18,2)`, Required)
  - `TotalTax` (`decimal(18,2)`, Required)
  - `Total` (`decimal(18,2)`, Required)
  - `TotalWeightKg` (`decimal(10,3)`, Required, default `0`)
  - `TotalSizeM2` (`decimal(10,4)`, Required, default `0`)
	
## Modelo de Datos - Bloque 3: Envíos, Auditoría de Pagos y Administración

- **`ShippingZones`** (Zonas geográficas de envío, ej: Península, Baleares, Portugal):
  - `Id` (`int`, PK, Required)
  - `Code` (`string(20)`, Required, Unique — ej: `"ES_PENINSULA"`, `"ES_BALEARES"`, `"PT"`)
  - `CountryCodes` (`string(100)`, Required — lista separada por comas, ej: `"ES"`)
  - `PostalCodePrefixes` (`string(250)`, Nullable — prefijos de CP incluidos o excluidos, ej: `"07"` para Baleares, `"35,38"` para Canarias)
  - `FreeShippingThreshold` (`decimal(18,2)`, Nullable — importe mínimo de pedido para envío gratis)
  - `IsActive` (`bool`, Required, default `true`)
  - Traducciones (`ShippingZoneTranslations`): `Name` (`string(100)`, Required), `EstimatedDeliveryText` (`string(100)`, Nullable — ej: `"3-5 días laborables"`).

- **`ShippingRates`** (Tramos de peso por zona, relación `1 : *` con `ShippingZones`):
  - `Id` (`int`, PK, Required)
  - `ShippingZoneId` (`int`, FK -> `ShippingZones`, Required)
  - `MinWeightKg` (`decimal(10,3)`, Required — ej: `0.000`)
  - `MaxWeightKg` (`decimal(10,3)`, Required — ej: `50.000`)
  - `Price` (`decimal(18,2)`, Required — precio con IVA incluido)
  - `VatRateId` (`int`, FK -> `VatRates`, Required)
  - `IsActive` (`bool`, Required, default `true`)

- **`PaymentLogs`** (Auditoría de comunicaciones con Redsys y PayPal):
  - `Id` (`int`, PK, Required)
  - `OrderHeaderId` (`int`, FK -> `OrderHeaders`, Nullable — nullable por si llega una notificación con número de pedido inválido)
  - `OrderNumber` (`string(10)`, Nullable)
  - `PaymentGateway` (`string(20)`, Required — `"REDSYS"`, `"PAYPAL"`)
  - `EventType` (`string(50)`, Required — ej: `"InitPayment"`, `"Webhook"`, `"Capture"`, `"Refund"`)
  - `GatewayResponseCode` (`string(50)`, Nullable — ej: `"0000"` en Redsys o `"COMPLETED"` en PayPal)
  - `IsSuccess` (`bool`, Required)
  - `RawPayload` (`string`, Required — JSON o parámetros recibidos/enviados para depuración)
  - `CreatedAt` (`DateTime`, Required)

- **`AdminUsers`** (Usuarios del panel de administración):
  - `Id` (`int`, PK, Required)
  - `Email` (`string(150)`, Required, Unique)
  - `PasswordHash` (`string(255)`, Required)
  - `FullName` (`string(150)`, Required)
  - `Role` (`string(30)`, Required, default `"Admin"` — `"SuperAdmin"`, `"Admin"`)
  - `IsActive` (`bool`, Required, default `true`)
  - `CreatedAt` (`DateTime`, Required)
  - `LastLoginAt` (`DateTime`, Nullable)
  
- **Data Seeder Inicial**: Al iniciar la aplicación, ejecutar un inicializador idempotente que cree datos maestros básicos (IVAs 21%/10%, Unidades de Venta, Métodos de Pago Redsys/PayPal) y un usuario `SuperAdmin` inicial leyendo `AdminSeed:Email` y `AdminSeed:Password` desde `IConfiguration` / variables de entorno (usando hashing seguro como `BCrypt` o `PasswordHasher<AdminUser>`).
## Convenciones de Código
- Código limpio, tipado estricto y manejo global de errores (`ProblemDetails` en .NET).
- Nunca hardcodear claves de API ni secretos de Redsys/PayPal; usar `IConfiguration` y variables de entorno.

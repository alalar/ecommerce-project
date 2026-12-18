# Contexto y Arquitectura del Proyecto

Eres un arquitecto de software senior. Ayúdame a desarrollar una aplicación web Full-Stack de e-commerce siguiendo estrictamente estas especificaciones:

## Estructura del Repositorio (Monorepo)
- `/backend`: API REST en **C# (.NET 10)**.
- `/frontend`: Aplicación web en Angular (última versión estable) con Server-Side Rendering (SSR).

## Stack Tecnológico y Reglas del Backend (`/backend`)
- **Framework**: ASP.NET Core Web API (.NET 10) con controladores limpios y rutas `/api/v1/...`.
- **Autenticación**: Autenticación propia con **JWT** emitido en cookie `HttpOnly` para el navegador y aceptado también por cabecera `Authorization: Bearer` para Scalar y clientes API (ver sección *Autenticación del frontend*), con roles (`SuperAdmin`, `Admin`, `Customer`).
  - **Flujo Híbrido (Guest + Cliente Registrado)**: La tienda permite comprar como invitado (*Guest Checkout*) sin registro previo. Opcionalmente, el usuario puede crear una cuenta (`Customer`) antes o después de comprar para guardar direcciones y vincular sus pedidos anteriores mediante su email.
  - **Administración**: Gestión separada en `AdminUsers` (`SuperAdmin`, `Admin`) para el panel de control.
- **Base de Datos**: Entity Framework Core 10.
  - Desarrollo local: **SQLite** (`Microsoft.EntityFrameworkCore.Sqlite`).
  - Producción (VPS): **PostgreSQL** (`Npgsql.EntityFrameworkCore.PostgreSQL`).
  - Configurar `Program.cs` para alternar el proveedor según `appsettings.json` o variables de entorno (`DatabaseProvider`).
- **Arquitectura**: Clean Architecture simplificada (`Controllers`, `Services`, `Data/DbContext`, `Entities`, `DTOs`).
- **Pagos**: Integración preparada para **Redsys** (firma HMAC SHA256, notificaciones webhook/IPN) y **PayPal** (REST API v2 / Orders).
- **Controladores:** Prohibir acceder a `DbContext` y a entidades desde un controller, siempre a través de un servicio. El servicio debe devolver DTOs —no entidades de EF—. El controller se limita a enlazar y validar la petición, invocar el servicio y traducir el resultado a una respuesta HTTP.
- **Traducciones:** Devolver primero la traducción del idioma solicitado; si no existe, usar la del idioma por defecto configurado —español por defecto—; si tampoco existe, devolver string.Empty. Los campos traducidos de salida nunca deben ser nulos.
- **Desplazamiento:** page debe ser mayor o igual que 1 y pageSize debe estar entre 1 y 100, ambos inclusive. Si alguno de estos valores no es válido, responder con 400. Calcular offset = ((long)page - 1) * pageSize. Si offset > int.MaxValue, responder con 400 antes de llamar a Skip. Si es válido, convertirlo a int y aplicarlo con Skip((int)offset).
- **Productos con referencias inactivas:** Un producto solo será visible en el catálogo y elegible para la compra si Product.IsActive, ProductCategory.IsActive, SalesUnit.IsActive y VatRate.IsActive son true. Si cualquiera de estas entidades está inactiva, el producto no debe aparecer en ningún endpoint público del catálogo ni poder incluirse en un pedido. El servicio de checkout debe volver a validar estas condiciones antes de crear el pedido. Si StockQuantity es 0, el producto seguirá visible como no disponible, pero no se podrá comprar; tampoco se permitirá pedir una cantidad superior al stock disponible.




## Stack Tecnológico y Reglas del Frontend (`/frontend`)
- **Framework**: Angular con Standalone Components, Signals, `@angular/common/http` (`withFetch()`) y SSR habilitado.
- **Compatibilidad SSR**: Nunca acceder directamente a `window`, `document` o `localStorage` sin comprobar antes `isPlatformBrowser(this.platformId)`.
- **Multilenguaje (i18n)**: Usar **Transloco (`@jsverse/transloco`)** con compatibilidad SSR.
  - Todos los textos visibles de la interfaz deben ir en `public/i18n/es.json` y `public/i18n/en.json`.
  - Utilizar el pipe `| transloco` o la directiva estructural `*transloco="let t"` en las plantillas HTML.
  - Nunca escribir textos estáticos directamente en los componentes.
- **Estilos y Diseño Responsive (Storefront Mobile-First + Admin Desktop-First)**:
  - Usar **TailwindCSS** y evitar archivos SCSS complejos salvo para variables globales o tokens de tema.
  - **Tienda Pública (Venta — Mobile-First estricto `sm:`, `md:`, `lg:`, `xl:`)**:
    - Diseñada priorizando la experiencia en móvil y escalando a escritorio.
    - Prohibido usar anchos fijos en píxeles (`w-[...]`) que provoquen scroll horizontal; usar contenedores fluidos (`w-full max-w-7xl mx-auto px-4 sm:px-6 lg:px-8`).
    - Navegación: Menú móvil tipo *drawer* en `< md` y barra horizontal en `>= md`.
    - Catálogo: grid responsivo (`grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4`).
    - Checkout y Carrito: 1 columna en móvil (resumen colapsable) y 2 columnas en escritorio (`lg:grid-cols-12`) con resumen *sticky* a la derecha.
    - Usabilidad táctil: Botones, selectores de cantidad y campos de formulario con altura mínima táctil (`min-h-11` / `py-2.5`).
  - **Panel de Administración (`/admin` — Desktop-First)**:
    - Optimizado para ordenador (`>= lg`), con barra lateral fija (*sidebar*), tablas densas para pedidos/productos (envueltas en `overflow-x-auto` para pantallas medianas) y formularios en rejilla (`grid-cols-2` / `grid-cols-3`) para editar cómodamente precios, impuestos y traducciones.



## Infraestructura, Docker y Despliegue en VPS (Caddy)
- **Contenedores (`docker-compose.yml` en la raíz)**:
  - `db`: PostgreSQL 17 con volumen persistente para datos (`postgres_data`) y red interna privada.
  - `backend`: API ASP.NET Core (.NET 10) expuesta solo en la red interna de Docker (puerto `8080`), configurada con `UseForwardedHeaders` (`ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto`) para trabajar detrás de proxy inverso.
  - `frontend`: Servidor Node.js con Angular SSR expuesto solo en la red interna de Docker (puerto `4000`). Debe soportar doble URL de API: URL interna de Docker (`http://backend:8080/api/v1`) cuando ejecuta en SSR y ruta relativa (`/api/v1`) en el navegador.
  - `caddy`: Reverse proxy oficial (`caddy:2-alpine`), único servicio con puertos `80` y `443` abiertos al exterior y volúmenes persistentes para certificados (`caddy_data`, `caddy_config`).
- **Enrutamiento en `Caddyfile`**:
  - `/api/*` y `/scalar/*` -> `reverse_proxy backend:8080`
  - `/*` -> `reverse_proxy frontend:4000`
  - HTTPS automático gestionado por Caddy mediante variable de entorno `{$DOMAIN}`.
- **CI/CD**: Workflows en `.github/workflows/` usando **GitHub Actions** para build, verificación y despliegue continuo al VPS mediante SSH (`docker compose up -d --build`).
- **Calidad de Portfolio**: Código bien estructurado, variables de entorno documentadas en `.env.example`, README profesional y endpoints documentados con OpenAPI nativo (`Microsoft.AspNetCore.OpenApi`) y **Scalar (`Scalar.AspNetCore`)** accesible en `/scalar/v1`.
  - Configurar el esquema JWT Bearer en OpenAPI y marcar como protegidas solo las operaciones con `[Authorize]`, respetando `[AllowAnonymous]`, para que Scalar permita autorizar y probar los endpoints protegidos sin marcar como privadas las rutas públicas.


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


	
## Modelo de Datos - Bloque 2: Clientes (Opcional), Pedidos y Pagos

Los pedidos soportan compra como invitado (`CustomerId = null`) o compra vinculada a un cliente registrado (`CustomerId != null`). Los datos fiscales y de envío en `OrderHeaders` actúan como *snapshot* inmutable de la compra.

- **Owned Types (Value Objects de EF Core)**:
  - Reutilizar estos Value Objects tanto en `Customers` / `CustomerAddresses` (datos por defecto) como en `OrderHeaders` (snapshot inmutable).
  - Configurar `.Navigation(o => o.Invoice).IsRequired(false)` y `.Navigation(o => o.ContactAddress).IsRequired(false)` en `OrderHeaders` dentro de `OnModelCreating`.
  - `FiscalContactInfo`: `FullNameOrCompany` (`string(150)`), `FirstName` (`string(100)`, Nullable), `LastName` (`string(100)`, Nullable), `VatNumber` (`string(30)`, Nullable), `Email` (`string(150)`), `Email2` (`string(150)`, Nullable), `Phone` (`string(30)`, Nullable), `Phone2` (`string(30)`, Nullable).
  - `AddressInfo`: `Street` (`string(200)`), `City` (`string(100)`), `PostalCode` (`string(20)`), `Province` (`string(100)`), `CountryCode` (`string(2)`, default `"ES"`).

- **`Customers`** (Cuentas opcionales de compradores):
  - `Id` (`int`, PK, Required)
  - `Email` (`string(150)`, Required, Unique — identificador de acceso / login)
  - `PasswordHash` (`string(255)`, Required)
  - `FiscalInfo` (`FiscalContactInfo`, Required — Owned Type con los datos personales/fiscales por defecto del cliente)
  - `PreferredLanguage` (`string(5)`, Required, default `"es"`)
  - `IsActive` (`bool`, Required, default `true`)
  - `CreatedAt` (`DateTime`, Required)
  - `LastLoginAt` (`DateTime`, Nullable)

- **`CustomerAddresses`** (Libreta de direcciones del cliente registrado, relación `1 : *` con `Customers`):
  - `Id` (`int`, PK, Required)
  - `CustomerId` (`int`, FK -> `Customers`, Required)
  - `Alias` (`string(50)`, Required — ej: `"Casa"`, `"Obra"`, `"Oficina"`)
  - `Address` (`AddressInfo`, Required — Owned Type)
  - `IsDefaultDelivery` (`bool`, Required, default `false`)
  - `IsDefaultInvoice` (`bool`, Required, default `false`)

- **`PaymentMethods`**:
  - `Id` (`int`, PK, Required)
  - `Code` (`string(20)`, Required, Unique — ej: `"REDSYS"`, `"PAYPAL"`)
  - `IsActive` (`bool`, Required, default `true`)
  - `DisplayOrder` (`int`, Required, default `0`)
  - Traducciones (`PaymentMethodTranslations`): `Name` (`string(100)`, Required), `Description` (`string(250)`, Nullable).

- **`OrderHeaders`**:
  - `Id` (`int`, PK, Required)
  - `CustomerId` (`int`, FK -> `Customers`, Nullable — `null` si fue compra Guest; se vincula si el usuario inicia sesión o registra cuenta)
  - `OrderNumber` (`string(12)`, Required, Unique — 12 caracteres: los 2 primeros son los dos últimos dígitos del año en curso y los 10 siguientes son un secuencial anual con ceros a la izquierda, ej. `"260000000001"`, compatible con Redsys)
  - `ExternalId` (`string(100)`, Nullable)
  - `ExternalId2` (`string(100)`, Nullable)
  - `OrderDate` (`DateTime`, Required)
  - `DeliveryDate` (`DateTime`, Nullable)
  - `OrderStatus` (`string(30)`, Required — `PendingPayment`, `Paid`, `Processing`, `Shipped`, `Delivered`, `Cancelled`)
  - `LanguageCode` (`string(5)`, Required — `"es"`, `"en"`)
  - `Customer` (`FiscalContactInfo`, Required — Owned Type, snapshot fiscal/personal del comprador)
  - `Invoice` (`FiscalContactInfo`, Nullable — Owned Type, snapshot fiscal alternativo si difiere del comprador)
  - `ContactAddress` (`AddressInfo`, Nullable — Owned Type)
  - `InvoiceAddress` (`AddressInfo`, Required — Owned Type)
  - `DeliveryAddress` (`AddressInfo`, Required — Owned Type)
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

- **Regla de Vinculación Post-Compra**:
  - Al registrarse un `Customer`, buscar automáticamente todos los `OrderHeaders` con `CustomerId == null` donde `Customer.Email` coincida (case-insensitive) con el email registrado y asignarles el nuevo `CustomerId`.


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
  - `OrderNumber` (`string(12)`, Nullable)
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
- **Longitudes de campos**: mantener los límites en una clase compartida de constantes (`backend/Api/Constants/FieldLengths.cs`) y reutilizarlos en `AppDbContext` (`HasMaxLength`) y los DTOs (`StringLength`), evitando duplicar valores numéricos.
- **Configuración operativa**: los valores configurables de ejecución (idioma por defecto, moneda de tienda, expiración JWT, plazos de reserva y frecuencia de limpieza, y ajustes de proveedores de pago) deben vivir en `appsettings.json`/variables de entorno, tener valores de desarrollo seguros y validarse al iniciar. No repetirlos como fallbacks en servicios, controladores, DTOs ni defaults del modelo EF; documentar sus nombres en `.env.example`. Los valores enviados por el cliente que sean opcionales deben resolverse desde la configuración antes de persistirlos.
- Nunca guardar credenciales activas, claves JWT, contraseñas de base de datos ni credenciales de `AdminSeed` en `appsettings.json` o `.env.example`. Usar .NET User Secrets en desarrollo y variables de entorno en despliegues; dejar vacíos los secretos de las plantillas y fallar con un mensaje claro si falta la configuración obligatoria.
- Nunca hardcodear claves de API ni secretos de Redsys/PayPal; usar `IConfiguration` y variables de entorno.
- **Cálculos monetarios**: Todos los precios de catálogo (`Products.Price`, `ShippingRates.Price`) incluyen IVA. Calcular el neto como `Math.Round(Total / (1 + TaxPercentage / 100m), 2, MidpointRounding.AwayFromZero)` y el impuesto como `Total - TotalNet` para que `TotalNet + TotalTax == Total`.
- **Fechas**: Guardar siempre en **UTC** (`DateTime.UtcNow`) para compatibilidad estricta con `timestamp with time zone` en PostgreSQL.


## Reglas de Validación y Normalización de Datos (Backend + Frontend)
Aplicar estas reglas tanto en los DTOs del backend (FluentValidation / DataAnnotations + normalización antes de guardar) como en los formularios reactivos de Angular:

- **Teléfonos (`Phone`, `Phone2`)**:
  - Normalizar eliminando espacios, paréntesis y guiones antes de validar.
  - Formato internacional obligatorio con prefijo de país (`+[código][número]`, ej. `+34600123456`).
  - Si el prefijo es `+34` (España), exigir exactamente **9 dígitos** empezando por `6`, `7`, `8` o `9` (`^\+34[6789]\d{8}$`). Para otros países, validar estándar E.164 (`^\+[1-9]\d{7,14}$`).
- **NIF / CIF / NIE / VAT (`VatNumber`)**:
  - Normalizar en mayúsculas y sin espacios ni guiones.
  - Si el país es `"ES"`, validar formato y **dígito/letra de control** real de **DNI** (`8 dígitos + letra`), **NIE** (`[XYZ] + 7 dígitos + letra`) y **CIF** (`[ABCDEFGHJNPQRSUVW] + 7 dígitos + control`).
  - Para otros países UE/internacionales, exigir prefijo de país + código alfanumérico (`^[A-Z]{2}[A-Z0-9]{2,13}$`).
- **Código Postal (`PostalCode`)**:
  - Si `CountryCode == "ES"`, exigir 5 dígitos en rango español `01000`–`52999` (`^(?:0[1-9]|[1-4]\d|5[0-2])\d{3}$`).
  - Para otros países, validar `^[A-Z0-9\s-]{3,10}$`.
- **Código de País (`CountryCode`)**: Código ISO 3166-1 alpha-2 de 2 letras mayúsculas (`^[A-Z]{2}$`, ej. `"ES"`, `"PT"`).
- **Emails (`Email`, `Email2`)**: Validar formato de correo y normalizar siempre en minúsculas (`Trim().ToLowerInvariant()`).
- **Slugs y SKUs**:
  - `UrlSlug`: minúsculas, números y guiones medios (`^[a-z0-9]+(?:-[a-z0-9]+)*$`).
  - `Sku`: mayúsculas, números, guiones medios y bajos (`^[A-Z0-9_-]{2,50}$`).
- **Numeración e idempotencia de pedidos y pagos**: Generar el secuencial anual de 12 caracteres (`AA` + 10 dígitos) con un contador transaccional y restricción única, nunca con MAX(OrderNumber) + 1. Aplicar las reglas de `Idempotency-Key`, transición temporal y reintentos definidas en la sección Idempotencia en checkout e inicio de pago.
- **Integridad de Catálogo y Pedidos**:
  - `Price >= 0`, `StockQuantity >= 0`, `Quantity >= 1`, `CoveragePerUnit > 0` (si no es nulo), `WeightKg >= 0`.
  - No permitir crear pedidos con líneas vacías ni con productos o referencias de catálogo inactivas (Product.IsActive, ProductCategory.IsActive, SalesUnit.IsActive, VatRate.IsActive), o con una cantidad superior al stock disponible.
- **Reserva de stock**: reservar y descontar el stock dentro de la transacción de creación del pedido. Mantener la reserva durante 20 minutos (configurable); los fallos de pago permiten reintentar mientras esté vigente. Al cancelar o vencer, restaurar el stock una sola vez. Un pago recibido tras vencer no reabre el pedido y requiere revisión/reembolso.
- **Resolución de envíos**: tratar `PostalCodePrefixes` como prefijos incluidos; sin prefijos, la zona aplica como general para sus países. Elegir el prefijo coincidente más largo. Si hay empate, una zona o tarifa es inválida, o no existe una zona/tarifa aplicable, rechazar el checkout y no crear el pedido.
- **Notificaciones de pago**: verificar la firma de Redsys/PayPal y contrastar número, importe y moneda antes de marcar como pagado; no confiar en la redirección del navegador. Deduplicar por identificador de evento y procesar cada transición de forma transaccional. Confirmar notificaciones repetidas sin volver a procesarlas. Registrar fallos y permitir reintentos mientras la reserva siga vigente.

## Configuración de API (desarrollo local y Docker con SSR)

- **Rutas relativas en el cliente:** Los servicios de Angular deben invocar siempre rutas relativas bajo `/api` (por ejemplo, `/api/v1/...`), sin fijar protocolo, host ni puerto en `environment.ts` ni en el código compilado para el navegador.
- **Desarrollo local (`ng serve`):** Redirigir `/api` al backend local (`http://localhost:5169`) mediante `proxy.conf.json` vinculado en `angular.json` (`serve.options.proxyConfig`), con `changeOrigin: true` y `secure: false`, evitando depender de URLs absolutas o reglas CORS adicionales en local.
- **Docker — navegador:** Mantener las llamadas relativas a `/api` para que el proxy inverso del despliegue las enrute hacia el contenedor de la API.
- **Docker — SSR (Node):** Resolver la URL interna del contenedor (`http://backend:8080`, coincidiendo con el servicio `backend` de `docker-compose.yml`) únicamente en ejecución de servidor (`isPlatformServer`) leyendo una variable de entorno de Node en tiempo de ejecución (como `process.env['API_INTERNAL_URL']`).
- **Aislamiento del bundle cliente:** Prohibir que hostnames internos de Docker, variables `process.env` o URLs privadas del servidor se incluyan, sustituyan en build o se serialicen en el código que descarga el navegador (incluyendo `TransferState`).

## Autenticación del frontend (cookies `HttpOnly`, SSR y CSRF)

- **Almacenamiento del JWT:** Prohibir guardar tokens de acceso o de refresco en `localStorage`, `sessionStorage` o cookies accesibles desde JavaScript, incluso comprobando `isPlatformBrowser`. La sesión del frontend se gestiona mediante cookies `HttpOnly`.
- **Compatibilidad con Scalar:** En `JwtBearerEvents.OnMessageReceived`, priorizar la cabecera `Authorization: Bearer <token>` cuando esté presente (para pruebas desde Scalar u otros clientes API) y, si falta, leer el JWT desde la cookie `HttpOnly`.
- **Comportamiento en navegador y recarga (F5):** Las llamadas relativas a `/api` envían la cookie automáticamente al mismo origen (vía `proxy.conf.json` en local y proxy inverso en Docker). No añadir cabeceras `Authorization` manualmente desde Angular ni cachear tokens en memoria persistente.
- **Comportamiento en SSR (Node):** En renderizado de servidor (`isPlatformServer`), reenviar únicamente la cabecera `Cookie` de la petición entrante (`REQUEST` en Angular) hacia la URL interna de la API. Prohibir compartir cookies o estado de sesión entre peticiones de distintos usuarios, y no serializar tokens ni cabeceras `Cookie` en `TransferState`.
- **Emisión y cierre de sesión (backend .NET):** El login establece la cookie de sesión y el logout la elimina usando `HttpOnly = true`, `SameSite = SameSiteMode.Lax` (obligatorio para conservar la sesión al volver desde redirecciones externas de Redsys y PayPal) y `Path = "/"`. Activar `Secure = true` siempre en HTTPS y en producción; permitir `false` únicamente en desarrollo local sobre HTTP plano.
- **Protección CSRF (antiforgery nativo de ASP.NET Core):** Usar exclusivamente `IAntiforgery` para generar y validar tokens; no implementar validación *double-submit* propia. Configurar `HeaderName = "X-CSRF-TOKEN"` y exponer `GET /api/v1/auth/csrf` usando `GetAndStoreTokens`. Mantener la cookie antiforgery protegida por ASP.NET Core separada y `HttpOnly = true`: `GetAndStoreTokens` la establece, pero devuelve el `RequestToken` por separado. Exponer explícitamente ese `RequestToken` a Angular en una cookie `XSRF-TOKEN` legible por JavaScript (`HttpOnly = false`, `SameSite = SameSiteMode.Lax`, `Path = "/"`, `Secure` en HTTPS); configurar el cliente Angular para copiar su valor a `X-CSRF-TOKEN`. Exigir ese header en todo `POST`, `PUT`, `PATCH` y `DELETE` autenticado por cookie. Eximir las peticiones autenticadas por cabecera `Authorization: Bearer` (Scalar) y los webhooks servidor a servidor firmados de Redsys y PayPal.
  En mutaciones sin sesión autenticada (login, registro y checkout de invitado), exigir también `X-CSRF-TOKEN` cuando la petición proceda del navegador (sin cabecera `Authorization: Bearer`) para evitar *login CSRF* y envíos cruzados, obteniendo antes el token mediante `GET /api/v1/auth/csrf` y renovándolo tras iniciar o cerrar sesión.



## Modo SSR por ruta (`app.routes.server.ts`)

- **Prohibido prerenderizar todo con `**`:** No aplicar `RenderMode.Prerender` de forma global sobre `**`. Declarar primero las rutas específicas y dejar el comodín `**` al final como respaldo (`RenderMode.Server`).
- **`RenderMode.Prerender` (estático en build):** Reservarlo únicamente para páginas públicas sin estado de sesión ni datos cambiantes (inicio informativo, aviso legal, privacidad, contacto o FAQ). Ninguna ruta prerenderizada puede leer cookies de sesión ni depender de datos en vivo de `/api`.
- **`RenderMode.Server` (SSR dinámico por petición):** Usarlo en catálogo, búsquedas, filtros y fichas con parámetros dinámicos (`/catalogo`, `/catalogo/:slug`) cuyos precios, stock o contenido cambien en tiempo real o requieran SEO actualizado.
- **`RenderMode.Client` (solo navegador):** Usarlo en áreas privadas o sin necesidad de SEO (`/admin/**`, perfil, cuenta o checkout) para evitar renderizar vistas dependientes de sesión en Node.

## Idioma y formato (cookie `lang`)

- **Fuente de verdad y persistencia:** Mantener una lista explícita de idiomas soportados (con `'es'` como respaldo y formato regional `'es-ES'`). Persistir la elección del usuario en una cookie accesible desde cliente y servidor (`lang`, `Path=/`, `SameSite=Lax`, sin `HttpOnly`, y `Secure` en HTTPS), evitando usar `localStorage` como fuente principal.
- **Resolución en SSR (Node):** Determinar el idioma en cada petición entrante (`REQUEST`) siguiendo este orden estricto:
  1. Cookie `lang` si coincide con un idioma soportado.
  2. Cabecera `Accept-Language` del navegador negociada contra los idiomas soportados.
  3. Idioma por defecto (`'es'`).
- **Hidratación consistente en navegador:** Inicializar la librería de traducción y el locale de formato (fechas, números y moneda) con el mismo idioma resuelto en SSR para evitar parpadeos al hidratar. Al cambiar de idioma en la interfaz, actualizar la cookie `lang` y recargar o refrescar los datos dependientes de idioma.
- **Mapeo entre cultura de formato y clave de traducción:** Usar una tabla explícita entre la cultura regional de formato (fechas, números y moneda) y el código corto aceptado por la API: `'es-ES' -> 'es'` y `'en-GB'` / `'en-US' -> 'en'`, cayendo siempre a `'es'` ante cualquier valor no soportado.
- **Sincronización con el backend (.NET):** Mantener el parámetro de query `languageCode` (`es` o `en`) en los endpoints que devuelvan contenido traducible (como `CatalogController`), enviando siempre el código corto mapeado y nunca la cultura completa (`es-ES`). Adjuntar además la cabecera `Accept-Language` con la cultura regional (`es-ES`, `en-GB`, etc.) en todas las llamadas a `/api` (desde navegador y desde SSR) para alinear `UseRequestLocalization` en validaciones y formatos sin modificar el contrato actual de query.


## Calidad UX, accesibilidad y verificación

- **HTML semántico y navegación por teclado:** Usar `<button type="button">` para acciones y `<a routerLink="...">` para navegación; evitar `<div>` o `<span>` con `(click)`. Garantizar recorrido lógico con `Tab`, foco visible (`:focus-visible`), cierre con `Escape` en modales o menús desplegables y contraste legible en texto y controles.
- **Formularios y anuncios accesibles:** Asociar cada campo (`<input>`, `<select>`, `<textarea>`) con su `<label for="...">`, añadir `aria-label` a botones que solo contengan icono y enlazar errores de validación mediante `aria-invalid` y `aria-describedby`.
- **Estados obligatorios en vistas conectadas a `/api`:** Modelar explícitamente carga, error, vacío y éxito (preferiblemente con señales en Angular) sin dejar pantallas en blanco:
  - **Carga:** Mostrar un indicador o *skeleton* que evite saltos de diseño, marcar la región con `aria-busy="true"` o `role="status"` y deshabilitar botones de envío para impedir peticiones duplicadas.
  - **Error:** Mostrar un mensaje claro e internacionalizado en el idioma activo (sin trazas técnicas ni respuestas crudas del servidor) dentro de `role="alert"`, ofreciendo reintento cuando proceda.
  - **Vacío:** Diferenciar una respuesta válida sin resultados de un fallo de red, explicando la ausencia de datos con una acción útil (por ejemplo, limpiar filtros o volver al catálogo).
- **Ejecución de `npm test`:** Lanzarlo tras crear o modificar servicios, interceptores, guardas, validaciones de formularios o transiciones entre estados de carga, error y vacío.
- **Ejecución de `npm run build`:** Lanzarlo antes de cerrar tareas que modifiquen rutas, `app.routes.server.ts`, plantillas, estilos, dependencias o código sensible a SSR, verificando compilación estricta y ausencia de APIs exclusivas de navegador (`window`, `document`) en servidor. Evitar ejecutarlo en retoques menores para ahorrar cuota.


## Idempotencia en checkout e inicio de pago

- Separa la clave de idempotencia del checkout de la del inicio de pago:
  - **Checkout:** usa una `Idempotency-Key` generada por intento de creación de pedido. Repetir la misma clave con el mismo contenido devuelve la respuesta original; repetirla con contenido distinto responde `409 Conflict`.
  - **Inicio de pago:** localiza el pedido por su `orderNumber` (validando propiedad del cliente autenticado o autorización de invitado) y usa `orderNumber` como clave de idempotencia del primer intento de pago. No uses la clave de idempotencia del checkout como identificador de búsqueda del pedido.
- **Contrato vigente:** el backend localiza el pedido por `orderNumber`; `Checkout-Idempotency-Key` se envía por separado para validar la autorización del pedido y nunca sustituye a la clave de idempotencia del pago.
- **Angular:** genera `Idempotency-Key` con `crypto.randomUUID()` por intento de compra, reutilízala en reintentos del mismo contenido, renuévala si cambia el contenido del carrito y límpiala del flujo de creación al recibir confirmación (`201` o respuesta idempotente). Si hace falta conservar una credencial de acceso de invitado para consultar o cancelar el pedido, persístela separada de la clave activa del checkout.
- **Reintentos tras fallo definitivo:**
  - `OrderNumber` tiene exactamente 12 caracteres (`AA` + 10 dígitos, ej. `260000000001`), por lo que no se debe concatenar `-{attempt}` al enviarlo a Redsys (`DS_MERCHANT_ORDER` admite un máximo de 12 caracteres alfanuméricos).
  - En pasarelas sin ese límite (como PayPal) puede usarse `{orderNumber}-{attempt}` para reintentar un pago rechazado sobre el mismo pedido.
  - En Redsys, cada reintento tras un rechazo definitivo debe generar un identificador alfanumérico de operación propio de máximo 12 caracteres y persistir su asociación con `OrderHeaderId` / `OrderNumber` en `PaymentLogs`.


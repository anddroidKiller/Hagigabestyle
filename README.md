# חגיגה בסטייל - Hagiga BaStyle

E-commerce store for disposable event products and party packages.

## Tech Stack

- **Backend**: .NET 10 Web API, Entity Framework Core, PostgreSQL
- **Frontend**: React 18, TypeScript, Vite, MUI v5
- **Payment**: Hyp Pay (default) or Tranzila (Israeli payment gateways)
- **Languages**: Hebrew (default, RTL) + English

## Prerequisites

- .NET SDK 10+
- Node.js 20+
- PostgreSQL 14+

## Getting Started

### 1. Database Setup

Create a PostgreSQL database:

```sql
CREATE DATABASE hagigabestyle;
```

### 2. Backend

```bash
cd backend/Hagigabestyle.API

# Update connection string in appsettings.json if needed
# Default: Host=localhost;Port=5432;Database=hagigabestyle;Username=postgres;Password=postgres

# Run (auto-migrates on startup in Development mode)
dotnet run
```

The API will start on `http://localhost:5000`.

### 3. Frontend

```bash
cd frontend

npm install
npm run dev
```

The app will start on `http://localhost:5173`.

### 4. Admin Panel

Navigate to `http://localhost:5173/admin/login`

Admin login is stored in the database; credentials are **not** committed to git. Configure them via environment variables or local secrets:

- **Production (Railway):** `Admin__Username`, `Admin__Password`, optionally `Admin__FullName`
- **Local:** copy `appsettings.Development.local.json.example` to `appsettings.Development.local.json`, or use User Secrets:

  ```bash
  cd backend/Hagigabestyle.API
  dotnet user-secrets set "Admin:Username" "your_admin_username"
  dotnet user-secrets set "Admin:Password" "your_strong_password"
  ```

On startup, if there is no admin user yet, one is created from config. If a user with `Admin:Username` already exists, the password is updated when `Admin:Password` in config does not match (so you can rotate the password by changing the env var and redeploying).

## Project Structure

```
Hagigabestyle/
├── backend/
│   └── Hagigabestyle.API/
│       ├── Controllers/     # API endpoints
│       ├── Models/          # Entity models
│       ├── DTOs/            # Data transfer objects
│       ├── Services/        # Business logic
│       ├── Data/            # DbContext + seed data
│       └── Middleware/      # Error handling
├── frontend/
│   └── src/
│       ├── components/      # Reusable UI components
│       ├── pages/           # Route pages
│       │   └── admin/       # Admin panel pages
│       ├── hooks/           # Custom hooks
│       ├── services/        # API client
│       ├── store/           # Zustand state management
│       ├── i18n/            # Translation files (he/en)
│       └── styles/          # Theme configuration
└── README.md
```

## API Endpoints

### Public
- `GET /api/categories` - List categories
- `GET /api/products?categoryId=N` - List products
- `GET /api/products/:id` - Product detail
- `GET /api/packages` - List packages
- `GET /api/packages/:id` - Package detail
- `POST /api/orders` - Create order
- `GET /api/payments/hyp-return` - Hyp Pay success redirect (verify + redirect to storefront)
- `POST /api/payments/tranzila-callback` - Tranzila payment webhook

### Admin (JWT)
- `POST /api/admin/login` - Authenticate
- `GET /api/admin/dashboard` - Dashboard stats
- CRUD: `/api/admin/products`, `/api/admin/categories`, `/api/admin/packages`
- `GET /api/admin/orders` - List orders
- `PUT /api/admin/orders/:id/status` - Update order status

## Hyp Pay Setup (recommended)

1. Get your terminal number (`Masof`), API `Key`, and `PassP` from Hyp (see [Hyp Pay docs](https://developers.hyp.co.il/pay/getting-started/prerequisites-and-initial-setup)).
2. In the **Hyp Pay portal**, set the **success page URL** to your public API endpoint:
   `https://YOUR_API_HOST/api/payments/hyp-return`
3. Set secrets via **environment variables** (Railway/production) or locally via **User Secrets** / `appsettings.Development.local.json` (see `appsettings.Development.local.json.example`). Do not commit `Masof`, `Key`, or `PassP` in `appsettings.json`.

   Production env vars: `HypPay__Masof`, `HypPay__Key`, `HypPay__PassP`, `HypPay__FrontendBaseUrl`, `Jwt__Key`, `Admin__Username`, `Admin__Password`, `Admin__FullName` (optional).

   Local User Secrets example:

   ```bash
   cd backend/Hagigabestyle.API
   dotnet user-secrets set "HypPay:Masof" "your_terminal"
   dotnet user-secrets set "HypPay:Key" "your_key"
   dotnet user-secrets set "HypPay:PassP" "your_passp"
   dotnet user-secrets set "HypPay:FrontendBaseUrl" "http://localhost:5173"
   dotnet user-secrets set "Jwt:Key" "your-local-jwt-key-at-least-32-chars"
   ```

4. Non-secret defaults in `appsettings.json`:

```json
{
  "Payments": {
    "Provider": "Hyp"
  },
  "HypPay": {
    "Masof": "",
    "Key": "",
    "PassP": "",
    "PageLang": "HEB",
    "BaseUrl": "https://pay.hyp.co.il/p/",
    "FrontendBaseUrl": "https://www.hagigabestyle.co.il"
  }
}
```

Checkout flow: the customer completes the cart → the API signs a Hyp payment page → the browser redirects to `pay.hyp.co.il` → after payment, Hyp redirects to `hyp-return`, the API verifies the transaction, marks the order **Paid**, and sends the customer to `/order-confirmation/{orderId}?payment=success`.

## Tranzila Setup (legacy)

Set `"Payments": { "Provider": "Tranzila" }` and configure:

```json
{
  "Tranzila": {
    "TerminalName": "your_terminal_name",
    "CallbackSecret": "your_callback_secret"
  }
}
```

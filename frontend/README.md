# Frontend integration

`kunuz-store.jsx` is the storefront and admin dashboard, connected to the API. It is a single React component; the original design is unchanged.

## Run it

It needs a React + Tailwind CSS project. To create one with Vite:

```bash
npm create vite@latest kunuz-web -- --template react
cd kunuz-web
npm install lucide-react tailwindcss @tailwindcss/vite
```

1. Copy `kunuz-store.jsx` into `src/`.
2. Add the `tailwindcss()` plugin from `@tailwindcss/vite` to `vite.config.js`.
3. Replace the contents of `src/index.css` with `@import "tailwindcss";`.
4. In `src/main.jsx`, import and render `./kunuz-store.jsx` instead of `./App.jsx`.
5. In `index.html`, use `<html lang="ar" dir="rtl">`.
6. Copy `.env.example` to `.env.local` and set `VITE_API_BASE_URL`.
7. Run `npm run dev`, and open `http://localhost:5173`. The dashboard is at `/#admin`.

The API must list the site's exact origin in `ALLOWED_ORIGIN`. In Development it already allows `http://localhost:5173`.

## Before going live

- Replace `STORE_WHATSAPP` and the phone numbers in `Footer` and `ContactView`. They are still placeholders.
- Serve the site over HTTPS.

## How it behaves

| Area | Behaviour |
|---|---|
| Placing an order | Each checkout gets one `Idempotency-Key`. Double-clicks and retries reuse it, so they cannot create a second order. It changes after a successful order or any cart change. |
| Prices | Refreshed when checkout opens. The confirmation page shows the total and address the API saved. |
| Quick order | Products with a size or colour open their page so the customer can choose. Out-of-stock products cannot be ordered. |
| Admin session | The token is kept in `sessionStorage`: it survives a refresh and is gone when the tab closes. Any `401` returns to the login page with an explanation. |
| Image uploads | Files go to `POST /admin/uploads` one by one. Type and the 5 MB limit are checked first in the browser, then again by the API. |
| Order dates | The date filter uses Cairo days, including summer time, and sends exact UTC times. |
| Errors | `ERROR_MESSAGES` maps every API `error.code` to Arabic. Add new codes there. |

## Known limits

- The storefront downloads the whole catalogue (50 products per request) and filters it in the browser. That suits a few hundred products; beyond that, use the API's `search`, `categoryId` and `page` parameters instead.
- The dashboard can rename categories, but setting an icon, colour or parent category is only possible through the API.
- The cart and its Idempotency-Key are persisted in localStorage across refreshes, and cleared after a successful order or cart reset.

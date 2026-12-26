import React, { createContext, useState, useEffect, useMemo, useRef, useCallback, useContext, useId } from "react";
import {
  Gem, UtensilsCrossed, Zap, Sofa, LayoutGrid, BedDouble,
  Search, ShoppingCart, ShoppingBag, MessageCircle, Phone, MapPin, Menu, X, Plus, Minus,
  Trash2, Pencil, ChevronDown, ChevronLeft, Check, Copy, Sun, Moon,
  Package, LogOut, Upload, ClipboardList, TrendingUp, Wallet, Lock, ArrowRight, Sparkles, Clock, Truck,
  XCircle, ShieldCheck, Info, PlusCircle, PackageSearch
} from "lucide-react";

/* ---------------------------------------------------------------
   API CLIENT
--------------------------------------------------------------- */
// Set VITE_API_BASE_URL at build time. In production the fallback is the site's own domain.
const API_BASE = (
  import.meta.env.VITE_API_BASE_URL ||
  (import.meta.env.DEV ? "http://localhost:5113/api/v1" : "/api/v1")
).replace(/\/+$/, "");

const MAX_IMAGE_BYTES = 5 * 1024 * 1024;
const IMAGE_TYPES = ["image/jpeg", "image/png", "image/webp"];
const PAGE_SIZE = 50; // the API's maximum

class ApiError extends Error {
  constructor(code, { status = 0, retryAfter = null } = {}) {
    super(code);
    this.code = code;
    this.status = status;
    this.retryAfter = retryAfter;
  }
}

const ERROR_MESSAGES = {
  NETWORK_ERROR: "تعذّر الاتصال بالخادم. تحقق من الإنترنت وحاول مرة أخرى.",
  INTERNAL_ERROR: "حدث خطأ غير متوقع. حاول مرة أخرى بعد قليل.",
  SERVICE_UNAVAILABLE: "الخدمة غير متاحة حاليًا. حاول مرة أخرى بعد قليل.",
  RATE_LIMITED: "محاولات كثيرة في وقت قصير. انتظر قليلًا ثم حاول مرة أخرى.",
  VALIDATION_ERROR: "بعض البيانات غير صحيحة أو ناقصة. راجعها وحاول مرة أخرى.",
  BAD_REQUEST: "الطلب غير صالح. حدّث الصفحة وحاول مرة أخرى.",
  METHOD_NOT_ALLOWED: "هذا الإجراء غير متاح.",
  UNSUPPORTED_MEDIA_TYPE: "نوع البيانات المرسلة غير مدعوم.",
  NOT_FOUND: "العنصر المطلوب غير موجود، وربما تم حذفه.",
  CONFLICT: "تم تعديل هذا العنصر من مكان آخر. حمّلنا أحدث نسخة، راجعها وحاول مرة أخرى.",
  // Orders
  PRODUCT_NOT_FOUND: "أحد المنتجات في سلتك لم يعد متاحًا. احذفه من السلة ثم أكمل الطلب.",
  OUT_OF_STOCK: "أحد المنتجات في سلتك نفد من المخزون. احذفه من السلة ثم أكمل الطلب.",
  INVALID_VARIANT: "الاختيار المحدد لأحد المنتجات لم يعد متاحًا. احذفه وأضفه مرة أخرى باختيار جديد.",
  IDEMPOTENCY_KEY_REUSED: "سبق أن استلمنا طلبًا من هذه السلة ببيانات مختلفة. إذا أردت تسجيل طلب جديد، اضغط «تأكيد الطلب» مرة أخرى.",
  // Admin
  INVALID_CREDENTIALS: "اسم المستخدم أو كلمة المرور غير صحيحة.",
  UNAUTHORIZED: "انتهت جلستك. سجّل الدخول مرة أخرى للمتابعة.",
  FORBIDDEN: "ليست لديك صلاحية لهذا الإجراء.",
  INVALID_STATUS_TRANSITION: "لا يمكن نقل الطلب إلى هذه الحالة من حالته الحالية.",
  CATEGORY_NOT_FOUND: "الفئة المحددة لم تعد موجودة.",
  CATEGORY_CYCLE: "لا يمكن وضع الفئة داخل نفسها أو داخل إحدى فئاتها الفرعية.",
  CATEGORY_IN_USE: "لا يمكن حذف فئة تحتوي على منتجات. انقل المنتجات أو احذفها أولًا.",
  CATEGORY_HAS_SUBCATEGORIES: "لا يمكن حذف فئة تحتوي على فئات فرعية. انقلها أو احذفها أولًا.",
  // Uploads
  INVALID_IMAGE: "الملف ليس صورة صالحة. استخدم JPG أو PNG أو WebP.",
  PAYLOAD_TOO_LARGE: "حجم الصورة أكبر من 5 ميجابايت.",
  STORAGE_UNAVAILABLE: "رفع الصور غير متاح حاليًا. حاول مرة أخرى بعد قليل.",
};

function errorMessage(error) {
  if (error?.code === "RATE_LIMITED" && error.retryAfter > 0) {
    const wait = error.retryAfter > 90
      ? `${Math.ceil(error.retryAfter / 60).toLocaleString("ar-EG")} دقيقة`
      : `${error.retryAfter.toLocaleString("ar-EG")} ثانية`;
    return `محاولات كثيرة في وقت قصير. حاول مرة أخرى بعد ${wait}.`;
  }
  return ERROR_MESSAGES[error?.code] || ERROR_MESSAGES.INTERNAL_ERROR;
}

/** Returns the envelope's `data`, or throws an ApiError with the API's error code. */
async function api(path, { method = "GET", json, form, token, headers = {}, timeout = 20000 } = {}) {
  let response, body;
  try {
    response = await fetch(`${API_BASE}${path}`, {
      method,
      headers: {
        ...(json !== undefined && { "Content-Type": "application/json" }),
        ...(token && { Authorization: `Bearer ${token}` }),
        ...headers,
      },
      body: form ?? (json !== undefined ? JSON.stringify(json) : undefined),
      signal: AbortSignal.timeout(timeout),
    });
    body = await response.json();
  } catch {
    // Offline, timed out, blocked, or not our API answering.
    throw new ApiError(response && !response.ok ? "SERVICE_UNAVAILABLE" : "NETWORK_ERROR", { status: response?.status });
  }
  if (body?.success) return body.data;
  throw new ApiError(body?.error?.code || "INTERNAL_ERROR", {
    status: response.status,
    retryAfter: Number(response.headers.get("Retry-After")) || null,
  });
}

/** The storefront filters in the browser, so it needs every product, not just the first page. */
async function fetchAllProducts() {
  const first = await api(`/products?page=1&limit=${PAGE_SIZE}`);
  const products = new Map(first.data.map((p) => [p.id, p]));
  for (let page = 2; page <= Math.ceil(first.total / PAGE_SIZE); page++) {
    const next = await api(`/products?page=${page}&limit=${PAGE_SIZE}`);
    next.data.forEach((p) => products.set(p.id, p));
  }
  return [...products.values()];
}

function newIdempotencyKey() {
  if (crypto.randomUUID) return crypto.randomUUID();
  // randomUUID only exists on https and localhost.
  return Array.from(crypto.getRandomValues(new Uint8Array(16)), (b) => b.toString(16).padStart(2, "0")).join("");
}

/* Admin session. sessionStorage survives a refresh but not closing the tab. */
const SESSION_KEY = "kunuz-admin-session";

function loadSession() {
  try {
    const session = JSON.parse(sessionStorage.getItem(SESSION_KEY));
    return session?.token && new Date(session.expiresAt) > new Date() ? session : null;
  } catch {
    return null;
  }
}

function storeSession(session) {
  try {
    if (session) sessionStorage.setItem(SESSION_KEY, JSON.stringify(session));
    else sessionStorage.removeItem(SESSION_KEY);
  } catch { /* storage is blocked: the session lasts until the page is refreshed */ }
}

/* ---------------------------------------------------------------
   CAIRO DATES
--------------------------------------------------------------- */
const CAIRO = "Africa/Cairo";
const cairoDate = (instant) => new Intl.DateTimeFormat("en-CA", { timeZone: CAIRO, year: "numeric", month: "2-digit", day: "2-digit" }).format(instant);
const formatDateTime = (iso) => new Date(iso).toLocaleString("ar-EG", { timeZone: CAIRO, dateStyle: "medium", timeStyle: "short" });

/** The instant a Cairo calendar day begins. Egypt is UTC+3 in summer and UTC+2 in winter. */
function cairoDayStart(day, addDays = 0) {
  const [y, m, d] = day.split("-").map(Number);
  const midnightUtc = Date.UTC(y, m - 1, d + addDays);
  const target = new Date(midnightUtc).toISOString().slice(0, 10);
  const summer = new Date(midnightUtc - 3 * 3600e3);
  return cairoDate(summer) === target ? summer : new Date(midnightUtc - 2 * 3600e3);
}

const cairoFrom = (day) => cairoDayStart(day).toISOString();
// The API includes the `to` instant itself, so this is the last one before the next Cairo day.
const cairoTo = (day) => new Date(cairoDayStart(day, 1) - 1).toISOString().replace("999Z", "9999999Z");

/* ---------------------------------------------------------------
   THEME
--------------------------------------------------------------- */
const THEME = `
  @import url('https://fonts.googleapis.com/css2?family=Cairo:wght@500;600;700;800;900&family=Tajawal:wght@300;400;500;700&display=swap');

  .kz-root{
    color-scheme: light;
    --bg: #F8F5EE;
    --surface: #FFFFFF;
    --surface-2: #F6F1E6;
    --input: #FFFFFF;
    --ink: #211C17;
    --ink-soft: #675C4E;
    --line: #E9DFCB;
    --input-line: #95876F;
    --primary: #1E4640;
    --primary-hover: #15332E;
    --on-primary: #F9F5EC;
    --primary-text: #1E4640;
    --primary-tint: #E7EFEB;
    --gold: #B8863B;
    --gold-hover: #C99A52;
    --on-gold: #1F1505;
    --gold-text: #85591A;
    --gold-tint: #F5EBD8;
    --rust: #A6472E;
    --on-rust: #FFFFFF;
    --rust-text: #A0412A;
    --rust-tint: #F8E9E3;
    --green: #1A6E3E;
    --blue: #225A9E;
    --purple: #6443A3;
    --whatsapp: #1A7741;
    --whatsapp-hover: #145E33;
    --glow: rgba(184,134,59,.20);
    --glow-2: rgba(30,70,64,.12);
    --scrim: rgba(24,19,12,.45);
    --shadow-sm: 0 1px 2px rgba(60,44,18,.05), 0 4px 14px rgba(60,44,18,.04);
    --shadow-lg: 0 2px 6px rgba(60,44,18,.05), 0 20px 44px -12px rgba(60,44,18,.20);
    font-family: 'Tajawal', sans-serif;
    background: var(--bg);
    color: var(--ink);
    direction: rtl;
    min-height: 100vh;
  }
  .kz-root[data-theme="dark"]{
    color-scheme: dark;
    --bg: #0E1110;
    --surface: #151A18;
    --surface-2: #1C2320;
    --input: #1C2320;
    --ink: #F4EFE6;
    --ink-soft: #A39A8B;
    --line: rgba(231,220,196,.12);
    --input-line: #6F7A74;
    --primary: #2B6A60;
    --primary-hover: #327A6F;
    --on-primary: #F9F5EC;
    --primary-text: #86CBBD;
    --primary-tint: #1A2B27;
    --gold: #DFB46B;
    --gold-hover: #EAC586;
    --on-gold: #1F1505;
    --gold-text: #DFB46B;
    --gold-tint: #2A2418;
    --rust: #B04E35;
    --on-rust: #FFFFFF;
    --rust-text: #F09B84;
    --rust-tint: #2E1D18;
    --green: #74CF9A;
    --blue: #8FBCF2;
    --purple: #C2AAF3;
    --glow: rgba(223,180,107,.13);
    --glow-2: rgba(43,106,96,.28);
    --scrim: rgba(0,0,0,.62);
    --shadow-sm: 0 1px 2px rgba(0,0,0,.30);
    --shadow-lg: 0 20px 48px -12px rgba(0,0,0,.65);
  }
  html:has(.kz-root){ background: #F8F5EE; }
  html:has(.kz-root[data-theme="dark"]){ background: #0E1110; }

  .kz-root *{ box-sizing: border-box; }
  .kz-root button:not(:disabled), .kz-root select, .kz-root label:has(input[type="checkbox"]){ cursor: pointer; }
  .kz-root, .kz-surface, .kz-card, .kz-input, .kz-chip, .kz-header, .kz-line{
    transition: background-color .3s ease, border-color .3s ease, color .3s ease, box-shadow .3s ease, transform .3s ease;
  }
  .kz-display{ font-family: 'Cairo', sans-serif; }
  .kz-surface{ background: var(--surface); }
  .kz-surface-2{ background: var(--surface-2); }
  .kz-bg{ background: var(--bg); }
  .kz-primary-bg{ background: var(--primary); color: var(--on-primary); }
  .kz-primary-text{ color: var(--primary-text); }
  .kz-gold-text{ color: var(--gold-text); }
  .kz-gold-bg{ background: var(--gold); color: var(--on-gold); }
  .kz-rust-text{ color: var(--rust-text); }
  .kz-soft{ color: var(--ink-soft); }
  .kz-line{ border-color: var(--line); }
  .kz-link{ transition: color .2s ease; }
  .kz-link:hover{ color: var(--primary-text); }
  .kz-hover{ transition: background-color .2s ease; }
  .kz-hover:hover{ background: color-mix(in srgb, var(--ink) 7%, transparent); }

  .kz-card{
    background: var(--surface);
    border: 1px solid var(--line);
    border-radius: 20px;
    box-shadow: var(--shadow-sm);
  }
  .kz-lift:hover, .kz-lift:focus-within{ transform: translateY(-4px); box-shadow: var(--shadow-lg); }
  .kz-header{
    background: color-mix(in srgb, var(--surface) 80%, transparent);
    border-bottom: 1px solid var(--line);
  }

  .kz-btn-primary, .kz-btn-gold, .kz-btn-outline, .kz-btn-whatsapp, .kz-btn-danger{
    font-family: 'Cairo', sans-serif;
    font-weight: 700;
    transition: background-color .2s ease, border-color .2s ease, color .2s ease, transform .15s ease, opacity .2s ease;
  }
  .kz-btn-primary:active, .kz-btn-gold:active, .kz-btn-outline:active, .kz-btn-whatsapp:active, .kz-btn-danger:active{ transform: scale(.98); }
  .kz-btn-primary{ background: var(--primary); color: var(--on-primary); }
  .kz-btn-primary:hover{ background: var(--primary-hover); }
  .kz-btn-gold{ background: var(--gold); color: var(--on-gold); }
  .kz-btn-gold:hover{ background: var(--gold-hover); }
  .kz-btn-outline{ background: transparent; border: 1.5px solid var(--primary-text); color: var(--primary-text); }
  .kz-btn-outline:hover{ background: var(--primary-tint); }
  .kz-btn-whatsapp{ background: var(--whatsapp); color: #fff; }
  .kz-btn-whatsapp:hover{ background: var(--whatsapp-hover); }
  .kz-btn-danger{ background: var(--rust); color: var(--on-rust); }
  .kz-btn-danger:hover{ opacity: .9; }
  /* Unavailable actions stay readable instead of fading out. */
  .kz-root .kz-btn-primary:disabled, .kz-root .kz-btn-outline:disabled{
    background: var(--surface-2); border-color: var(--line); color: var(--ink-soft); cursor: not-allowed; transform: none;
  }

  .kz-chip{
    border: 1px solid var(--line);
    color: var(--ink-soft);
    font-family: 'Cairo', sans-serif;
    font-weight: 600;
    background: var(--surface);
  }
  .kz-chip:hover{ border-color: var(--primary-text); color: var(--primary-text); }
  .kz-chip.active{ background: var(--primary); border-color: var(--primary); color: var(--on-primary); }

  .kz-input{
    background: var(--input);
    border: 1px solid var(--input-line);
    color: var(--ink);
    font-family: 'Tajawal', sans-serif;
  }
  .kz-input::placeholder{ color: var(--ink-soft); opacity: 1; }
  .kz-input option{ background: var(--surface); color: var(--ink); }
  .kz-input:focus{ outline: none; border-color: var(--primary-text); box-shadow: 0 0 0 3px color-mix(in srgb, var(--primary-text) 22%, transparent); }
  .kz-input[aria-invalid="true"]{ border-color: var(--rust-text); }

  .kz-pill{
    --tone: var(--ink-soft);
    color: var(--tone);
    background: color-mix(in srgb, var(--tone) 11%, var(--surface));
    border: 1px solid color-mix(in srgb, var(--tone) 38%, var(--surface));
  }

  .kz-hero{ position: relative; isolation: isolate; }
  .kz-hero::before{
    content: ''; position: absolute; inset: -120px 0 auto; height: 760px; max-height: calc(100% + 120px); z-index: -1; pointer-events: none;
    background:
      radial-gradient(48% 60% at 22% 38%, var(--glow), transparent 70%),
      radial-gradient(40% 55% at 82% 20%, var(--glow-2), transparent 70%);
  }
  .kz-tile{
    position: relative; overflow: hidden; isolation: isolate;
    border-radius: 22px; color: #fff;
    transition: transform .35s cubic-bezier(.2,.7,.3,1), box-shadow .35s ease;
  }
  .kz-tile::before{
    content: ''; position: absolute; inset: 0; z-index: -1;
    background: linear-gradient(165deg, rgba(255,255,255,.08), rgba(0,0,0,.42) 50%, rgba(0,0,0,.62));
  }
  .kz-tile:hover{ transform: translateY(-4px); box-shadow: var(--shadow-lg); }
  .kz-tile svg{ transition: transform .35s cubic-bezier(.2,.7,.3,1); }
  .kz-tile:hover svg{ transform: scale(1.12) rotate(-4deg); }
  .kz-tile-count{ background: rgba(0,0,0,.42); color: #fff; }

  .kz-media{ background: var(--surface-2); }
  .kz-zoom{ transition: transform .6s cubic-bezier(.2,.7,.3,1); }
  .group:hover .kz-zoom{ transform: scale(1.05); }
  .kz-bone{ background: color-mix(in srgb, var(--ink) 9%, transparent); border-radius: 10px; }

  .kz-nav{ position: relative; }
  .kz-nav::after{
    content: ''; position: absolute; inset-inline: 4px; bottom: 0; height: 2px; border-radius: 2px;
    background: var(--gold); transform: scaleX(0); transition: transform .25s ease;
  }
  .kz-nav[aria-current="page"]::after{ transform: scaleX(1); }

  .kz-scrollbar{ scrollbar-width: thin; scrollbar-color: var(--input-line) transparent; }
  .kz-no-scrollbar{ scrollbar-width: none; }
  .kz-no-scrollbar::-webkit-scrollbar{ display: none; }

  .kz-fade-in{ animation: kzFadeIn .4s ease both; }
  .kz-pop{ animation: kzPop .25s cubic-bezier(.2,.8,.3,1) both; }
  .kz-slide{ animation: kzSlide .32s cubic-bezier(.2,.8,.3,1) both; }
  .kz-scrim{ background: var(--scrim); animation: kzFade .2s ease both; }
  @keyframes kzFade{ from{ opacity: 0; } }
  @keyframes kzFadeIn{ from{ opacity: 0; transform: translateY(8px); } }
  @keyframes kzPop{ from{ opacity: 0; transform: translateY(10px) scale(.97); } }
  @keyframes kzSlide{ from{ transform: translateX(100%); } }

  .kz-focus:focus-visible, .kz-root a:focus-visible{ outline: 2px solid var(--gold-text); outline-offset: 2px; }

  @media (prefers-reduced-motion: reduce){
    .kz-root, .kz-root *, .kz-root *::before, .kz-root *::after{
      animation-duration: .01ms !important; animation-iteration-count: 1 !important; transition-duration: .01ms !important;
    }
    .kz-lift:hover, .kz-lift:focus-within, .kz-tile:hover, .kz-tile:hover svg, .group:hover .kz-zoom{ transform: none; }
  }
`;

/* ---------------------------------------------------------------
   BROWSER STORAGE
--------------------------------------------------------------- */
const THEME_KEY = "kunuz-theme";
const CART_KEY = "kunuz-cart";
const CHECKOUT_KEY = "kunuz-checkout-key";

// Storage can be blocked or full. The shop still works; it just forgets on refresh.
function readStored(key) {
  try { return localStorage.getItem(key); } catch { return null; }
}

function writeStored(key, value) {
  try {
    if (value === null) localStorage.removeItem(key);
    else localStorage.setItem(key, value);
  } catch { /* see above */ }
}

/** Keeps only well-formed lines, because anything may have edited the stored value. */
function loadCart() {
  try {
    const items = JSON.parse(readStored(CART_KEY));
    return items.filter((it) =>
      typeof it?.cartId === "string" && typeof it.productId === "string" && typeof it.name === "string" &&
      Number.isFinite(it.price) && Number.isInteger(it.qty) && it.qty >= 1 && it.qty <= 99);
  } catch {
    return [];
  }
}

const ThemeContext = createContext({ theme: "light", toggleTheme: () => {} });

/** Follows the device until the visitor chooses a theme, then remembers that choice. */
function useTheme() {
  const [chosen, setChosen] = useState(() => {
    const stored = readStored(THEME_KEY);
    return stored === "dark" || stored === "light" ? stored : null;
  });
  const [system, setSystem] = useState(() => window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light");

  useEffect(() => {
    const query = window.matchMedia("(prefers-color-scheme: dark)");
    const onChange = (e) => setSystem(e.matches ? "dark" : "light");
    query.addEventListener("change", onChange);
    return () => query.removeEventListener("change", onChange);
  }, []);

  const theme = chosen || system;
  return useMemo(() => ({
    theme,
    toggleTheme: () => {
      const next = theme === "dark" ? "light" : "dark";
      writeStored(THEME_KEY, next);
      setChosen(next);
    },
  }), [theme]);
}

/* ---------------------------------------------------------------
   DATA
--------------------------------------------------------------- */
const ICONS = {
  UtensilsCrossed, Zap, Sofa, LayoutGrid, BedDouble, Gem
};

// Shown for a product without photos.
const PLACEHOLDER_IMAGE = "data:image/svg+xml," + encodeURIComponent(
  '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 52"><rect width="64" height="52" fill="#EFE7D6"/><path d="M20 34l8-10 6 7 4-4 6 7z" fill="#C9B88F"/><circle cx="41" cy="19" r="3" fill="#C9B88F"/></svg>'
);
const productImage = (product, index = 0) => product.images[index] || PLACEHOLDER_IMAGE;

/** A category id together with everything below it, as the API does for ?categoryId=. */
function withSubcategories(categories, id) {
  const ids = new Set([id]);
  // A Set visits items added while iterating, so this walks every level and cannot loop forever.
  for (const current of ids) categories.forEach((c) => c.parentCategoryId === current && ids.add(c.id));
  return ids;
}

const GOVERNORATES = [
  "القاهرة", "الجيزة", "الإسكندرية", "الدقهلية", "البحيرة", "الفيوم", "الغربية",
  "الإسماعيلية", "المنوفية", "المنيا", "القليوبية", "الوادي الجديد", "السويس",
  "أسوان", "أسيوط", "بني سويف", "بورسعيد", "دمياط", "جنوب سيناء", "كفر الشيخ",
  "مطروح", "الأقصر", "قنا", "شمال سيناء", "سوهاج", "الشرقية", "البحر الأحمر",
];

// `next` mirrors the API's rules, so the dashboard only offers changes that will be accepted.
const ORDER_STATUSES = [
  { key: "new", label: "جديد", color: "var(--blue)", next: ["confirmed", "cancelled"] },
  { key: "confirmed", label: "تم التأكيد", color: "var(--primary-text)", next: ["preparing", "cancelled"] },
  { key: "preparing", label: "قيد التجهيز", color: "var(--gold-text)", next: ["shipped", "cancelled"] },
  { key: "shipped", label: "تم الشحن", color: "var(--purple)", next: ["delivered", "cancelled"] },
  { key: "delivered", label: "تم التسليم", color: "var(--green)", next: [] },
  { key: "cancelled", label: "ملغي", color: "var(--rust-text)", next: [] },
];


const LOGO_DATA_URI = "data:image/webp;base64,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";

const STORE_WHATSAPP = "201001234567"; // TODO: replace with the real store WhatsApp number

const formatPrice = (n) => `${n.toLocaleString("ar-EG")} ج.م`;

const discountPercent = (product) =>
  product.oldPrice > product.price ? Math.round((1 - product.price / product.oldPrice) * 100) : 0;

function discountLabel(product) {
  const percent = discountPercent(product);
  return percent >= 1 ? `خصم ${percent.toLocaleString("ar-EG")}٪` : "عرض خاص";
}

function productCountLabel(n) {
  if (n === 0) return "لا منتجات";
  if (n === 1) return "منتج واحد";
  if (n === 2) return "منتجان";
  return `${n.toLocaleString("ar-EG")} ${n % 100 >= 3 && n % 100 <= 10 ? "منتجات" : "منتج"}`;
}

const whatsappLink = (text) => `https://wa.me/${STORE_WHATSAPP}?text=${encodeURIComponent(text)}`;
const WHATSAPP_GREETING = "مرحبًا كنوز، أريد الاستفسار عن منتجاتكم";

/* ---------------------------------------------------------------
   SMALL SHARED UI PIECES
--------------------------------------------------------------- */
function ThemeToggle({ labelled = false }) {
  const { theme, toggleTheme } = useContext(ThemeContext);
  const Icon = theme === "dark" ? Sun : Moon;
  const label = theme === "dark" ? "الوضع الفاتح" : "الوضع الداكن";
  return (
    <button
      type="button" onClick={toggleTheme} aria-label={label} title={label}
      className={`kz-hover kz-focus flex items-center gap-2 ${labelled ? "px-4 py-2.5 rounded-xl text-sm font-bold whitespace-nowrap" : "p-2.5 rounded-full"}`}
    >
      <Icon size={labelled ? 16 : 19} /> {labelled && label}
    </button>
  );
}

function Badge({ children, tone = "gold" }) {
  const toneClass = { gold: "kz-gold-bg", primary: "kz-primary-bg", rust: "kz-btn-danger" }[tone];
  return (
    <span className={`inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs kz-display font-bold whitespace-nowrap ${toneClass}`}>
      {children}
    </span>
  );
}

function StatusPill({ status }) {
  const info = ORDER_STATUSES.find((s) => s.key === status) || ORDER_STATUSES[0];
  return (
    <span className="kz-pill inline-flex items-center gap-1.5 px-3 py-1 rounded-full text-xs kz-display font-bold whitespace-nowrap" style={{ "--tone": info.color }}>
      <span className="w-1.5 h-1.5 rounded-full" style={{ background: "currentColor" }} />
      {info.label}
    </span>
  );
}

/** Dialog behaviour: focus moves in and stays in, Escape closes, the page behind stops scrolling. */
function useDialog(open, onClose) {
  const ref = useRef(null);
  const close = useRef(onClose);
  useEffect(() => { close.current = onClose; });

  useEffect(() => {
    if (!open) return;
    const opener = document.activeElement;
    const overflow = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    ref.current?.focus();

    const onKeyDown = (e) => {
      if (e.key === "Escape") return close.current();
      if (e.key !== "Tab" || !ref.current) return;
      const items = [...ref.current.querySelectorAll("a[href], button:not(:disabled), input:not([hidden]), select, textarea")];
      if (items.length === 0) return;
      const first = items[0], last = items[items.length - 1];
      const active = document.activeElement;
      if (e.shiftKey && (active === first || active === ref.current)) { e.preventDefault(); last.focus(); }
      else if (!e.shiftKey && active === last) { e.preventDefault(); first.focus(); }
    };
    document.addEventListener("keydown", onKeyDown);
    return () => {
      document.removeEventListener("keydown", onKeyDown);
      document.body.style.overflow = overflow;
      opener?.focus?.();
    };
  }, [open]);

  return ref;
}

function Modal({ open, onClose, title, children, wide }) {
  const ref = useDialog(open, onClose);
  if (!open) return null;
  return (
    <div className="kz-scrim fixed inset-0 z-[100] flex items-center justify-center p-4 backdrop-blur-sm" onMouseDown={onClose}>
      <div
        ref={ref} role="dialog" aria-modal="true" aria-label={title} tabIndex={-1}
        className={`kz-surface kz-pop rounded-3xl w-full ${wide ? "max-w-3xl" : "max-w-md"} max-h-[88vh] overflow-y-auto kz-scrollbar border kz-line outline-none`}
        style={{ boxShadow: "var(--shadow-lg)" }}
        onMouseDown={(e) => e.stopPropagation()}
      >
        <div className="flex items-center justify-between px-6 py-4 border-b kz-line sticky top-0 kz-surface z-10">
          <h3 className="kz-display font-bold text-lg">{title}</h3>
          <button type="button" onClick={onClose} className="p-2 rounded-full kz-hover kz-focus" aria-label="إغلاق">
            <X size={19} />
          </button>
        </div>
        <div className="p-6">{children}</div>
      </div>
    </div>
  );
}

function Toasts({ toasts }) {
  return (
    <div className="fixed bottom-24 left-4 sm:left-6 z-[200] flex flex-col gap-2" aria-live="polite">
      {toasts.map((t) => (
        <div
          key={t.id} role={t.tone === "error" ? "alert" : "status"}
          className="kz-card kz-pop px-4 py-3 flex items-center gap-3 text-sm font-medium"
          style={{ maxWidth: "min(24rem, calc(100vw - 2rem))", boxShadow: "var(--shadow-lg)" }}
        >
          <span className="kz-pill w-7 h-7 rounded-full flex items-center justify-center flex-shrink-0" style={{ "--tone": t.tone === "error" ? "var(--rust-text)" : "var(--green)" }}>
            {t.tone === "error" ? <XCircle size={15} /> : <Check size={15} />}
          </span>
          {t.message}
        </div>
      ))}
    </div>
  );
}

function EmptyState({ icon: Icon, title, sub, children }) {
  return (
    <div className="kz-fade-in flex flex-col items-center justify-center text-center py-16 px-4">
      <div className="w-16 h-16 rounded-2xl flex items-center justify-center mb-4" style={{ background: "var(--primary-tint)" }}>
        <Icon size={26} className="kz-primary-text" />
      </div>
      <p className="kz-display font-bold text-lg mb-1">{title}</p>
      {sub && <p className="kz-soft text-sm max-w-xs leading-6">{sub}</p>}
      {children && <div className="mt-5">{children}</div>}
    </div>
  );
}

function Spinner({ size = 16 }) {
  return (
    <span
      role="status" aria-label="جارٍ التحميل"
      className="inline-block rounded-full animate-spin flex-shrink-0"
      style={{ width: size, height: size, border: "2px solid currentColor", borderTopColor: "transparent" }}
    />
  );
}

function Bone({ className = "" }) {
  return <div className={`kz-bone ${className}`} />;
}

/** Announces loading once; the grey shapes inside are decoration. */
function Skeleton({ children, className = "" }) {
  return (
    <div role="status" aria-label="جارٍ التحميل" className={`animate-pulse ${className}`}>{children}</div>
  );
}

const PRODUCT_GRID = "grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-4 gap-3 sm:gap-5";

function ProductGridSkeleton({ count = 8 }) {
  return (
    <Skeleton className={PRODUCT_GRID}>
      {Array.from({ length: count }, (_, i) => (
        <div key={i} className="kz-card overflow-hidden">
          <Bone className="aspect-square !rounded-none" />
          <div className="p-4 flex flex-col gap-3">
            <Bone className="h-3 w-1/3" /><Bone className="h-4 w-4/5" /><Bone className="h-4 w-1/2" /><Bone className="h-9 w-full !rounded-full mt-1" />
          </div>
        </div>
      ))}
    </Skeleton>
  );
}

function ListSkeleton({ rows = 5 }) {
  return (
    <Skeleton className="flex flex-col gap-3">
      {Array.from({ length: rows }, (_, i) => (
        <div key={i} className="kz-card p-5 flex items-center justify-between gap-6"><Bone className="h-4 w-1/3" /><Bone className="h-6 w-24 !rounded-full" /></div>
      ))}
    </Skeleton>
  );
}

function LoadError({ message, onRetry }) {
  return (
    <EmptyState icon={Info} title="تعذّر تحميل البيانات" sub={message}>
      <button onClick={onRetry} className="px-6 py-3 rounded-full kz-btn-primary text-sm kz-focus">إعادة المحاولة</button>
    </EmptyState>
  );
}

function Stepper({ value, onChange, min = 1, max = 99 }) {
  return (
    <div className="inline-flex items-center border rounded-full kz-line kz-surface overflow-hidden">
      <button type="button" className="px-3 py-2 kz-hover kz-focus rounded-full disabled:opacity-40" disabled={value <= min} onClick={() => onChange(Math.max(min, value - 1))} aria-label="إنقاص">
        <Minus size={14} />
      </button>
      <span className="min-w-[2rem] text-center font-bold kz-display text-sm" aria-live="polite">{value.toLocaleString("ar-EG")}</span>
      <button type="button" className="px-3 py-2 kz-hover kz-focus rounded-full disabled:opacity-40" disabled={value >= max} onClick={() => onChange(Math.min(max, value + 1))} aria-label="زيادة">
        <Plus size={14} />
      </button>
    </div>
  );
}

const INPUT = "kz-input w-full rounded-xl px-4 py-3 text-sm kz-focus";

/** Connects a label, its control and its error message. `children` receives the props for the control. */
function Field({ label, error, className = "", children }) {
  const id = useId();
  return (
    <div className={className}>
      <label htmlFor={id} className="text-sm font-bold kz-display block mb-1.5">{label}</label>
      {children({ id, "aria-invalid": !!error, "aria-describedby": error ? `${id}-error` : undefined })}
      {error && <p id={`${id}-error`} className="text-xs mt-1.5 kz-rust-text">{error}</p>}
    </div>
  );
}

/* ---------------------------------------------------------------
   HEADER / FOOTER
--------------------------------------------------------------- */
function Logo({ onClick, size = 44, showWordmark = true }) {
  const Tag = onClick ? "button" : "div";
  return (
    <Tag onClick={onClick} className="flex items-center gap-2.5 kz-focus rounded-lg" aria-label={onClick ? "كنوز - الصفحة الرئيسية" : undefined}>
      <img
        src={LOGO_DATA_URI}
        alt={onClick ? "" : "شعار كنوز"}
        style={{ width: size, height: size }}
        className="object-contain flex-shrink-0"
      />
      {showWordmark && (
        <span className="flex flex-col items-start leading-none gap-1">
          <span className="kz-display font-extrabold text-xl kz-primary-text">كنوز</span>
          <span className="text-[10px] tracking-[.12em] kz-soft" style={{ fontFamily: "sans-serif" }}>KUNUZ HOME</span>
        </span>
      )}
    </Tag>
  );
}

const NAV = [["الرئيسية", "home"], ["المنتجات", "products"], ["تواصل معنا", "contact"]];

function Header({ view, setView, cartCount, onOpenCart, onSearch, mobileOpen, setMobileOpen }) {
  const current = view === "product" ? "products" : view;
  const go = (target) => setView(target, target === "products" ? null : undefined);
  return (
    <header className="kz-header sticky top-0 z-40 backdrop-blur-md">
      <div className="max-w-6xl mx-auto px-4 sm:px-6 h-[68px] flex items-center justify-between gap-3">
        <Logo onClick={() => setView("home")} />
        <nav className="hidden md:flex items-center gap-7" aria-label="التنقل الرئيسي">
          {NAV.map(([label, target]) => (
            <button
              key={target} onClick={() => go(target)} aria-current={current === target ? "page" : undefined}
              className={`kz-nav kz-display font-semibold text-sm px-1 py-2 kz-focus rounded ${current === target ? "kz-primary-text" : "kz-soft kz-link"}`}
            >
              {label}
            </button>
          ))}
        </nav>
        <div className="flex items-center gap-0.5 sm:gap-1">
          <button onClick={onSearch} className="p-2.5 rounded-full kz-hover kz-focus" aria-label="البحث عن منتج"><Search size={19} /></button>
          <ThemeToggle />
          <button onClick={onOpenCart} className="relative p-2.5 rounded-full kz-hover kz-focus" aria-label={cartCount > 0 ? `سلة الطلب، ${cartCount.toLocaleString("ar-EG")}` : "سلة الطلب"}>
            <ShoppingBag size={19} />
            {cartCount > 0 && (
              <span key={cartCount} className="kz-gold-bg kz-pop absolute top-0 left-0 text-[10px] font-bold kz-display rounded-full min-w-[18px] h-[18px] px-1 flex items-center justify-center" style={{ boxShadow: "0 0 0 2px var(--surface)" }}>
                {cartCount.toLocaleString("ar-EG")}
              </span>
            )}
          </button>
          <a href={whatsappLink(WHATSAPP_GREETING)} target="_blank" rel="noreferrer" className="hidden lg:inline-flex items-center gap-1.5 px-4 py-2 mr-2 rounded-full kz-btn-whatsapp text-xs">
            <MessageCircle size={15} /> واتساب
          </a>
          <button className="md:hidden p-2.5 rounded-full kz-hover kz-focus" onClick={() => setMobileOpen(!mobileOpen)} aria-label="القائمة" aria-expanded={mobileOpen}>
            {mobileOpen ? <X size={20} /> : <Menu size={20} />}
          </button>
        </div>
      </div>
      {mobileOpen && (
        <nav className="kz-surface kz-fade-in md:hidden border-t kz-line px-4 py-3 flex flex-col gap-1" aria-label="قائمة الهاتف">
          {NAV.map(([label, target]) => (
            <button
              key={target} onClick={() => go(target)} aria-current={current === target ? "page" : undefined}
              className={`kz-display font-semibold text-sm text-right px-4 py-3 rounded-xl kz-focus ${current === target ? "kz-primary-bg" : "kz-hover"}`}
            >
              {label}
            </button>
          ))}
        </nav>
      )}
    </header>
  );
}

function Footer({ categories, setView }) {
  const topLevel = categories.filter((c) => !c.parentCategoryId).slice(0, 6);
  return (
    <footer className="mt-20 border-t kz-line kz-surface">
      <div className="max-w-6xl mx-auto px-4 sm:px-6 py-12 grid gap-10 sm:grid-cols-3">
        <div>
          <Logo size={52} />
          <p className="kz-soft text-sm mt-4 leading-7 max-w-xs">
            كل ما يحتاجه بيتك من أدوات وأثاث وسجاد وتحف، بجودة موثوقة وأسعار تناسبك.
          </p>
        </div>
        {topLevel.length > 0 && (
          <div>
            <p className="kz-display font-bold mb-4 text-sm">الفئات</p>
            <div className="flex flex-col gap-2.5">
              {topLevel.map((c) => (
                <button key={c.id} onClick={() => setView("products", c.id)} className="text-sm kz-soft kz-link text-right kz-focus rounded w-fit">
                  {c.name}
                </button>
              ))}
            </div>
          </div>
        )}
        <div>
          <p className="kz-display font-bold mb-4 text-sm">تواصل معنا</p>
          <div className="flex flex-col gap-3 text-sm kz-soft">
            <span className="flex items-center gap-2.5"><Phone size={15} className="kz-gold-text" /> <span dir="ltr">01001234567</span></span>
            <span className="flex items-center gap-2.5"><MapPin size={15} className="kz-gold-text" /> الفيوم، مصر</span>
            <span className="flex items-center gap-2.5"><Clock size={15} className="kz-gold-text" /> يوميًا 10ص - 10م</span>
          </div>
        </div>
      </div>
      <div className="border-t kz-line px-4 py-5 text-center">
        <p className="text-xs kz-soft">© {new Date().getFullYear()} كنوز. جميع الحقوق محفوظة.</p>
      </div>
    </footer>
  );
}

/* ---------------------------------------------------------------
   PRODUCT CARD
--------------------------------------------------------------- */
function ProductCard({ product, categories, onOpen, onQuickOrder }) {
  const cat = categories.find((c) => c.id === product.categoryId);
  return (
    <article className="kz-card kz-lift overflow-hidden flex flex-col group">
      {/* The title below is the keyboard and screen-reader link to the same page. */}
      <button type="button" tabIndex={-1} aria-hidden="true" onClick={() => onOpen(product.id)} className="kz-media block relative aspect-square overflow-hidden w-full">
        <img src={productImage(product)} alt="" className={`w-full h-full object-cover kz-zoom ${product.inStock ? "" : "grayscale opacity-60"}`} loading="lazy" />
        <span className="absolute top-3 right-3 flex flex-col items-start gap-1.5">
          {product.oldPrice && <Badge tone="rust">{discountLabel(product)}</Badge>}
        </span>
      </button>
      <div className="p-3.5 sm:p-4 flex flex-col gap-1.5 flex-1">
        {cat && <span className="text-[11px] kz-gold-text font-bold">{cat.name}</span>}
        <h3>
          <button type="button" onClick={() => onOpen(product.id)} className="kz-display font-bold text-sm sm:text-[15px] leading-snug text-right kz-focus kz-link rounded line-clamp-2">
            {product.name}
          </button>
        </h3>
        <div className="mt-auto pt-2 flex flex-wrap items-baseline gap-x-2">
          <span className="kz-display font-extrabold text-base sm:text-lg">{formatPrice(product.price)}</span>
          {product.oldPrice && <s className="text-xs kz-soft">{formatPrice(product.oldPrice)}</s>}
        </div>
        <button
          type="button"
          onClick={() => onQuickOrder(product)}
          disabled={!product.inStock}
          className="mt-2 w-full py-2.5 rounded-full kz-btn-primary text-xs kz-focus"
        >
          {!product.inStock ? "غير متوفر حاليًا" : product.variants.length > 0 ? `اختر ${product.variants[0].label}` : "اطلب الآن"}
        </button>
      </div>
    </article>
  );
}

/* ---------------------------------------------------------------
   HOME VIEW
--------------------------------------------------------------- */
function CategoryBento({ categories, products, onOpen }) {
  // The fullest category gets the large tile.
  const tiles = categories
    .filter((c) => !c.parentCategoryId)
    .map((c) => {
      const ids = withSubcategories(categories, c.id);
      return { ...c, count: products.filter((p) => ids.has(p.categoryId)).length };
    })
    .sort((a, b) => b.count - a.count);
  return (
    <div className="grid grid-cols-2 sm:grid-cols-3 gap-3 sm:gap-4">
      {tiles.map((c, i) => {
        const Icon = ICONS[c.icon] || Gem;
        const big = i === 0;
        return (
          <button
            key={c.id}
            onClick={() => onOpen(c.id)}
            className={`kz-tile kz-focus flex flex-col justify-between items-stretch gap-4 p-4 text-right ${big ? "col-span-2 sm:row-span-2 min-h-[170px] sm:min-h-[250px] sm:p-6" : "min-h-[117px]"}`}
            style={{ background: c.color }}
          >
            <Icon size={big ? 34 : 21} strokeWidth={1.6} />
            <span className="flex flex-wrap items-end justify-between gap-2">
              <span className={`kz-display font-bold ${big ? "text-xl sm:text-2xl" : "text-sm"}`}>{c.name}</span>
              <span className="kz-tile-count text-[11px] font-medium px-2.5 py-1 rounded-full whitespace-nowrap">{productCountLabel(c.count)}</span>
            </span>
          </button>
        );
      })}
    </div>
  );
}

function Home({ loading, categories, products, setView, onOpenProduct, onQuickOrder }) {
  const featured = products.filter((p) => p.featured);
  const shown = featured.length > 0 ? featured : products.slice(0, 8);
  const hasTiles = loading || categories.length > 0;
  return (
    <div className="kz-fade-in">
      {/* HERO */}
      <section className="kz-hero">
        <div className={`max-w-6xl mx-auto px-4 sm:px-6 pt-12 pb-16 sm:pt-16 sm:pb-20 grid gap-12 items-center ${hasTiles ? "lg:grid-cols-2" : ""}`}>
          <div>
            <span className="kz-pill inline-flex items-center gap-1.5 px-3.5 py-1.5 rounded-full text-xs font-bold kz-display mb-6" style={{ "--tone": "var(--gold-text)" }}>
              <Sparkles size={13} /> متجرك المنزلي المحلي
            </span>
            <h1 className="kz-display font-extrabold text-[2.6rem] sm:text-6xl leading-[1.2] mb-6">
              كنوز بيتك،<br /><span className="kz-gold-text">بين يديك</span>
            </h1>
            <p className="kz-soft text-base sm:text-lg leading-8 mb-9 max-w-md">
              كنوز هو وجهتك لكل ما يحتاجه منزلك؛ من الأدوات المنزلية والكهربائية إلى المفروشات والسجاد والمراتب والتحف النادرة، بجودة موثوقة وأسعار تنافسية.
            </p>
            <div className="flex flex-wrap items-center gap-3">
              <button onClick={() => setView("products", null)} className="px-8 py-3.5 rounded-full kz-btn-primary kz-focus">
                تسوّق الآن
              </button>
              <a href={whatsappLink(WHATSAPP_GREETING)} target="_blank" rel="noreferrer" className="flex items-center gap-2 px-6 py-3.5 rounded-full kz-btn-outline">
                <MessageCircle size={17} /> تواصل واتساب
              </a>
            </div>
          </div>
          {loading ? (
            <Skeleton className="grid grid-cols-2 sm:grid-cols-3 gap-3 sm:gap-4">
              <Bone className="col-span-2 sm:row-span-2 min-h-[170px] sm:min-h-[250px] !rounded-[22px]" />
              {[1, 2, 3, 4].map((i) => <Bone key={i} className="min-h-[117px] !rounded-[22px]" />)}
            </Skeleton>
          ) : (
            <CategoryBento categories={categories} products={products} onOpen={(id) => setView("products", id)} />
          )}
        </div>
      </section>

      {/* FEATURED */}
      <section className="max-w-6xl mx-auto px-4 sm:px-6 py-10">
        <div className="flex items-end justify-between gap-4 mb-7">
          <div>
            <h2 className="kz-display font-extrabold text-2xl sm:text-3xl">{loading || featured.length > 0 ? "منتجات مميزة وعروض" : "أحدث المنتجات"}</h2>
            <p className="kz-soft text-sm mt-1.5">أفضل اختياراتنا لهذا الأسبوع</p>
          </div>
          <button onClick={() => setView("products", null)} className="flex items-center gap-1 text-sm font-bold kz-primary-text kz-focus rounded whitespace-nowrap">
            عرض الكل <ChevronLeft size={16} />
          </button>
        </div>
        {loading ? <ProductGridSkeleton count={4} /> : shown.length === 0 ? (
          <EmptyState icon={Package} title="المنتجات في الطريق" sub="نجهّز المتجر الآن. تواصل معنا عبر واتساب لأي استفسار." />
        ) : (
          <div className={PRODUCT_GRID}>
            {shown.map((p) => (
              <ProductCard key={p.id} product={p} categories={categories} onOpen={onOpenProduct} onQuickOrder={onQuickOrder} />
            ))}
          </div>
        )}
      </section>

      {/* CTA BANNER */}
      <section className="max-w-6xl mx-auto px-4 sm:px-6 py-6">
        <div className="kz-primary-bg rounded-[28px] p-8 sm:p-12 flex flex-col sm:flex-row items-center justify-between gap-6 relative overflow-hidden isolate">
          <span className="absolute -z-10 right-1/3 -top-40 w-96 h-96 rounded-full" style={{ background: "radial-gradient(closest-side, rgba(223,180,107,.16), transparent)" }} />
          <div className="text-center sm:text-right">
            <h3 className="kz-display font-extrabold text-2xl sm:text-3xl mb-2">جهّز بيتك بكل سهولة</h3>
            <p className="text-sm" style={{ color: "#E3EBE7" }}>اطلب الآن وسنوصلك بالتفاصيل عبر واتساب فورًا</p>
          </div>
          <button onClick={() => setView("products", null)} className="px-8 py-3.5 rounded-full kz-btn-gold whitespace-nowrap kz-focus">
            استعرض المنتجات
          </button>
        </div>
      </section>

      {/* ABOUT / TRUST */}
      <section className="max-w-6xl mx-auto px-4 sm:px-6 pt-12 grid sm:grid-cols-3 gap-4 sm:gap-5">
        {[
          { icon: ShieldCheck, title: "جودة موثوقة", sub: "نختار كل قطعة بعناية لتدوم معك طويلًا." },
          { icon: Truck, title: "توصيل لجميع المحافظات", sub: "نوصل طلبك أينما كنت داخل مصر." },
          { icon: MessageCircle, title: "دعم مباشر عبر واتساب", sub: "تواصل معنا لأي استفسار قبل أو بعد الطلب." },
        ].map((f) => (
          <div key={f.title} className="kz-card p-6 flex sm:flex-col gap-4">
            <span className="w-11 h-11 rounded-xl flex items-center justify-center flex-shrink-0" style={{ background: "var(--gold-tint)" }}>
              <f.icon size={20} className="kz-gold-text" />
            </span>
            <div>
              <p className="kz-display font-bold mb-1">{f.title}</p>
              <p className="text-sm kz-soft leading-6">{f.sub}</p>
            </div>
          </div>
        ))}
      </section>
    </div>
  );
}

/* ---------------------------------------------------------------
   PRODUCTS VIEW
--------------------------------------------------------------- */
// The API already returns the newest products first.
const SORTS = {
  newest: { label: "الأحدث" },
  cheapest: { label: "السعر: من الأقل للأعلى", compare: (a, b) => a.price - b.price },
  priciest: { label: "السعر: من الأعلى للأقل", compare: (a, b) => b.price - a.price },
};

function ProductsView({ loading, categories, products, initialCategory, focusSearch, onSearchFocused, onOpenProduct, onQuickOrder }) {
  const [activeCat, setActiveCat] = useState(initialCategory || "all");
  const [query, setQuery] = useState("");
  const [sort, setSort] = useState("newest");
  const [inStockOnly, setInStockOnly] = useState(false);
  const [offersOnly, setOffersOnly] = useState(false);
  const searchRef = useRef(null);

  useEffect(() => { setActiveCat(initialCategory || "all"); }, [initialCategory]);
  useEffect(() => {
    if (!focusSearch) return;
    searchRef.current?.focus();
    onSearchFocused();
  }, [focusSearch, onSearchFocused]);

  const filtered = useMemo(() => {
    const categoryIds = activeCat === "all" ? null : withSubcategories(categories, activeCat);
    const matches = products.filter((p) => {
      const catOk = !categoryIds || categoryIds.has(p.categoryId);
      const qOk = !query.trim() || p.name.includes(query.trim()) || p.desc.includes(query.trim());
      return catOk && qOk && (!inStockOnly || p.inStock) && (!offersOnly || p.oldPrice);
    });
    const { compare } = SORTS[sort];
    return compare ? matches.sort(compare) : matches;
  }, [products, categories, activeCat, query, sort, inStockOnly, offersOnly]);

  const reset = () => { setActiveCat("all"); setQuery(""); setInStockOnly(false); setOffersOnly(false); };
  const toggles = [["المتوفر فقط", inStockOnly, setInStockOnly], ["العروض فقط", offersOnly, setOffersOnly]];

  return (
    <div className="max-w-6xl mx-auto px-4 sm:px-6 py-10 kz-fade-in">
      <h1 className="kz-display font-extrabold text-3xl sm:text-4xl mb-2">منتجاتنا</h1>
      <p className="kz-soft text-sm mb-7">تصفّح كل كنوز البيت في مكان واحد</p>

      <div className="flex flex-col gap-4 mb-8">
        <div className="flex flex-wrap items-center gap-3">
          <div className="relative flex-1 min-w-[220px] max-w-md">
            <Search size={17} className="absolute right-4 top-1/2 -translate-y-1/2 kz-soft pointer-events-none" />
            <input
              ref={searchRef} type="search" aria-label="ابحث عن منتج"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              placeholder="ابحث عن منتج..."
              className="kz-input w-full rounded-full py-3 pr-11 pl-4 text-sm kz-focus"
            />
          </div>
          <select aria-label="ترتيب المنتجات" value={sort} onChange={(e) => setSort(e.target.value)} className="kz-input rounded-full px-4 py-3 text-sm kz-focus">
            {Object.entries(SORTS).map(([key, s]) => <option key={key} value={key}>{s.label}</option>)}
          </select>
          {toggles.map(([label, on, setOn]) => (
            <button key={label} type="button" aria-pressed={on} onClick={() => setOn(!on)} className={`kz-chip px-4 py-2.5 rounded-full text-sm kz-focus flex items-center gap-1.5 ${on ? "active" : ""}`}>
              {on && <Check size={14} />} {label}
            </button>
          ))}
        </div>
        <div className="flex gap-2 overflow-x-auto kz-no-scrollbar -mx-4 px-4 sm:mx-0 sm:px-0 py-1 sm:flex-wrap">
          {[{ id: "all", name: "الكل" }, ...categories].map((c) => (
            <button key={c.id} type="button" aria-pressed={activeCat === c.id} onClick={() => setActiveCat(c.id)} className={`kz-chip px-4 py-2 rounded-full text-sm kz-focus whitespace-nowrap ${activeCat === c.id ? "active" : ""}`}>
              {c.name}
            </button>
          ))}
        </div>
      </div>

      {loading ? <ProductGridSkeleton /> : filtered.length === 0 ? (
        <EmptyState icon={PackageSearch} title="لا توجد نتائج" sub="جرّب كلمة بحث مختلفة أو خفّف عوامل التصفية">
          <button onClick={reset} className="px-6 py-2.5 rounded-full kz-btn-outline text-sm kz-focus">مسح التصفية</button>
        </EmptyState>
      ) : (
        <>
          <p className="text-xs kz-soft mb-4" aria-live="polite">{productCountLabel(filtered.length)}</p>
          <div className={PRODUCT_GRID}>
            {filtered.map((p) => (
              <ProductCard key={p.id} product={p} categories={categories} onOpen={onOpenProduct} onQuickOrder={onQuickOrder} />
            ))}
          </div>
        </>
      )}
    </div>
  );
}

/* ---------------------------------------------------------------
   PRODUCT DETAIL VIEW
--------------------------------------------------------------- */
const ASSURANCES = [
  { icon: Wallet, label: "الدفع عند الاستلام" },
  { icon: Truck, label: "توصيل لجميع المحافظات" },
  { icon: ShieldCheck, label: "معاينة قبل الاستلام" },
];

function ProductDetailSkeleton() {
  return (
    <Skeleton className="max-w-6xl mx-auto px-4 sm:px-6 py-10 grid lg:grid-cols-2 gap-10">
      <Bone className="aspect-square !rounded-3xl" />
      <div className="flex flex-col gap-5 pt-4"><Bone className="h-4 w-24" /><Bone className="h-9 w-3/4" /><Bone className="h-8 w-40" /><Bone className="h-24 w-full" /><Bone className="h-12 w-full !rounded-full" /></div>
    </Skeleton>
  );
}

function ProductDetail({ product, products, categories, setView, onAddToCart, onOrderNow, onOpenProduct, onQuickOrder }) {
  const [activeImg, setActiveImg] = useState(0);
  const [qty, setQty] = useState(1);
  const [variantChoice, setVariantChoice] = useState(
    product.variants && product.variants.length ? "" : null
  );
  const cat = categories.find((c) => c.id === product.categoryId);

  useEffect(() => {
    setActiveImg(0);
    setQty(1);
    setVariantChoice(product.variants && product.variants.length ? "" : null);
  }, [product.id]);

  const needsVariant = product.variants && product.variants.length > 0;
  const choiceMissing = needsVariant && !variantChoice;
  const ready = product.inStock && !choiceMissing;

  const related = products
    .filter((p) => p.id !== product.id && p.categoryId === product.categoryId)
    .sort((a, b) => b.inStock - a.inStock)
    .slice(0, 4);

  return (
    <div className="max-w-6xl mx-auto px-4 sm:px-6 py-8 kz-fade-in">
      <button onClick={() => setView("products", product.categoryId)} className="flex items-center gap-1.5 text-sm kz-soft kz-link mb-6 kz-focus rounded">
        <ArrowRight size={16} /> رجوع للمنتجات
      </button>

      <div className="grid lg:grid-cols-2 gap-8 lg:gap-14">
        <div>
          <div className="kz-card kz-media overflow-hidden aspect-square mb-3 relative">
            <img key={activeImg} src={productImage(product, activeImg)} alt={product.name} className="w-full h-full object-cover kz-fade-in" />
            {product.oldPrice && <span className="absolute top-4 right-4"><Badge tone="rust">{discountLabel(product)}</Badge></span>}
          </div>
          {product.images.length > 1 && (
            <div className="flex gap-3 overflow-x-auto kz-no-scrollbar p-1 -m-1">
              {product.images.map((im, i) => (
                <button
                  key={i} onClick={() => setActiveImg(i)} aria-label={`صورة ${(i + 1).toLocaleString("ar-EG")}`} aria-pressed={i === activeImg}
                  className="kz-media w-[72px] h-[72px] rounded-2xl overflow-hidden flex-shrink-0 kz-focus transition-opacity"
                  style={{ border: `2px solid ${i === activeImg ? "var(--gold-text)" : "transparent"}`, opacity: i === activeImg ? 1 : 0.65 }}
                >
                  <img src={im} alt="" className="w-full h-full object-cover" />
                </button>
              ))}
            </div>
          )}
        </div>

        <div className="lg:pt-4">
          {cat && <span className="text-xs font-bold kz-gold-text kz-display">{cat.name}</span>}
          <h1 className="kz-display font-extrabold text-2xl sm:text-4xl mt-2 mb-4 leading-snug">{product.name}</h1>
          <div className="flex flex-wrap items-center gap-3 mb-6">
            <span className="kz-display font-extrabold text-3xl">{formatPrice(product.price)}</span>
            {product.oldPrice && <s className="kz-soft text-base">{formatPrice(product.oldPrice)}</s>}
            {product.oldPrice && <span className="kz-pill px-3 py-1 rounded-full text-xs font-bold kz-display" style={{ "--tone": "var(--rust-text)" }}>وفّر {formatPrice(product.oldPrice - product.price)}</span>}
          </div>
          {product.desc && <p className="kz-soft leading-8 mb-7 whitespace-pre-line">{product.desc}</p>}

          {needsVariant && product.variants.map((v) => (
            <div key={v.label} className="mb-6" role="group" aria-label={v.label}>
              <p className="text-sm font-bold kz-display mb-2.5">{v.label}{variantChoice && <span className="kz-soft font-medium">: {variantChoice}</span>}</p>
              <div className="flex flex-wrap gap-2">
                {v.options.map((opt) => (
                  <button
                    key={opt} type="button" aria-pressed={variantChoice === opt}
                    onClick={() => setVariantChoice(opt)}
                    className={`kz-chip px-5 py-2.5 rounded-xl text-sm kz-focus ${variantChoice === opt ? "active" : ""}`}
                  >
                    {opt}
                  </button>
                ))}
              </div>
            </div>
          ))}

          <div className="flex items-center gap-4 mb-6">
            <span className="text-sm font-bold kz-display">الكمية</span>
            <Stepper value={qty} onChange={setQty} />
          </div>

          {!product.inStock && <p className="text-sm font-bold mb-3 kz-rust-text">هذا المنتج غير متوفر حاليًا</p>}
          {product.inStock && choiceMissing && <p className="text-xs mb-3 kz-rust-text">الرجاء اختيار {product.variants[0].label} قبل المتابعة</p>}

          <div className="flex flex-col sm:flex-row gap-3">
            <button disabled={!ready} onClick={() => onOrderNow(product, qty, variantChoice)} className="flex-1 py-4 rounded-full kz-btn-primary kz-focus">
              اطلب الآن
            </button>
            <button disabled={!ready} onClick={() => onAddToCart(product, qty, variantChoice)} className="flex-1 py-4 rounded-full kz-btn-outline kz-focus">
              أضف للسلة
            </button>
          </div>

          <ul className="kz-surface-2 rounded-2xl mt-7 px-3 py-4 grid grid-cols-3 gap-2">
            {ASSURANCES.map((a) => (
              <li key={a.label} className="flex flex-col items-center text-center gap-2 text-xs font-medium leading-5">
                <a.icon size={19} strokeWidth={1.7} className="kz-gold-text" /> {a.label}
              </li>
            ))}
          </ul>
        </div>
      </div>

      {related.length > 0 && (
        <section className="mt-16">
          <h2 className="kz-display font-extrabold text-2xl mb-6">منتجات مشابهة</h2>
          <div className={PRODUCT_GRID}>
            {related.map((p) => (
              <ProductCard key={p.id} product={p} categories={categories} onOpen={onOpenProduct} onQuickOrder={onQuickOrder} />
            ))}
          </div>
        </section>
      )}
    </div>
  );
}

/* ---------------------------------------------------------------
   CART DRAWER
--------------------------------------------------------------- */
function CartLine({ item, updateQty, removeItem }) {
  return (
    <div className="flex gap-3.5">
      <img src={item.image} alt="" className={`kz-media w-[72px] h-[72px] rounded-2xl object-cover flex-shrink-0 ${item.unavailable ? "grayscale opacity-60" : ""}`} />
      <div className="flex-1 min-w-0">
        <div className="flex items-start justify-between gap-2">
          <p className="kz-display font-bold text-sm line-clamp-2 leading-6">{item.name}</p>
          <button type="button" onClick={() => removeItem(item.cartId)} className="p-1.5 -mt-0.5 rounded-lg kz-soft kz-hover kz-focus" aria-label={`حذف ${item.name}`}>
            <Trash2 size={15} />
          </button>
        </div>
        {item.variantChoice && <p className="text-xs kz-soft">{item.variantLabel}: {item.variantChoice}</p>}
        {item.unavailable && <p className="text-xs font-bold kz-rust-text">لم يعد متوفرًا. احذفه لإتمام الطلب.</p>}
        <div className="flex items-center justify-between mt-2">
          <Stepper value={item.qty} onChange={(v) => updateQty(item.cartId, v)} />
          <span className="kz-display font-bold text-sm">{formatPrice(item.price * item.qty)}</span>
        </div>
      </div>
    </div>
  );
}

function CartDrawer({ open, onClose, cart, updateQty, removeItem, total, goCheckout }) {
  const ref = useDialog(open, onClose);
  if (!open) return null;
  return (
    <div className="kz-scrim fixed inset-0 z-[110] flex justify-start backdrop-blur-sm" onMouseDown={onClose}>
      <div
        ref={ref} role="dialog" aria-modal="true" aria-label="سلة الطلب" tabIndex={-1}
        className="kz-surface kz-slide w-full max-w-md h-full flex flex-col outline-none" style={{ boxShadow: "var(--shadow-lg)" }}
        onMouseDown={(e) => e.stopPropagation()}
      >
        <div className="flex items-center justify-between px-6 h-[68px] border-b kz-line flex-shrink-0">
          <h3 className="kz-display font-bold text-lg flex items-center gap-2.5"><ShoppingBag size={19} className="kz-gold-text" /> سلة الطلب</h3>
          <button type="button" onClick={onClose} className="p-2 rounded-full kz-hover kz-focus" aria-label="إغلاق"><X size={19} /></button>
        </div>
        <div className="flex-1 overflow-y-auto kz-scrollbar p-6">
          {cart.length === 0 ? (
            <EmptyState icon={ShoppingCart} title="سلتك فارغة" sub="أضف منتجات لتظهر هنا" />
          ) : (
            <div className="flex flex-col gap-6">
              {cart.map((item) => <CartLine key={item.cartId} item={item} updateQty={updateQty} removeItem={removeItem} />)}
            </div>
          )}
        </div>
        {cart.length > 0 && (
          <div className="border-t kz-line p-6">
            <div className="flex items-center justify-between mb-5">
              <span className="kz-soft text-sm">الإجمالي</span>
              <span className="kz-display font-extrabold text-2xl">{formatPrice(total)}</span>
            </div>
            <button type="button" onClick={goCheckout} className="w-full py-4 rounded-full kz-btn-primary kz-focus">
              إتمام الطلب
            </button>
          </div>
        )}
      </div>
    </div>
  );
}

/* ---------------------------------------------------------------
   CHECKOUT VIEW
--------------------------------------------------------------- */
function CheckoutSteps({ current }) {
  return (
    <ol className="flex items-center justify-center gap-2 sm:gap-3 mb-10 text-xs sm:text-sm kz-display font-bold">
      {["السلة", "البيانات", "التأكيد"].map((label, i) => (
        <li key={label} aria-current={i === current ? "step" : undefined} className={`flex items-center gap-2 sm:gap-3 ${i > current ? "kz-soft" : ""}`}>
          {i > 0 && <span className="w-6 sm:w-14 h-px" style={{ background: "var(--input-line)" }} />}
          <span className={`w-7 h-7 rounded-full flex items-center justify-center text-xs ${i < current ? "kz-gold-bg" : i === current ? "kz-primary-bg" : "border kz-line"}`}>
            {i < current ? <Check size={14} /> : (i + 1).toLocaleString("ar-EG")}
          </span>
          {label}
        </li>
      ))}
    </ol>
  );
}

function CheckoutView({ cart, total, updateQty, removeItem, setView, placeOrder, placing }) {
  const [form, setForm] = useState({ name: "", phone: "", governorate: "", address: "", notes: "" });
  const [errors, setErrors] = useState({});

  const set = (k, v) => setForm((f) => ({ ...f, [k]: v }));

  const submit = () => {
    const errs = {};
    if (!form.name.trim()) errs.name = "الاسم مطلوب";
    if (!/^01[0125][0-9]{8}$/.test(form.phone.trim())) errs.phone = "رقم هاتف غير صحيح (مثال: 01012345678)";
    if (!form.governorate) errs.governorate = "الرجاء اختيار المحافظة";
    if (!form.address.trim()) errs.address = "العنوان مطلوب";
    if (cart.length === 0) errs.cart = "السلة فارغة";
    setErrors(errs);
    if (Object.keys(errs).length === 0) placeOrder(form);
  };

  const formRef = useRef(null);
  useEffect(() => {
    if (Object.keys(errors).length > 0) formRef.current?.querySelector('[aria-invalid="true"]')?.focus();
  }, [errors]);

  if (cart.length === 0) {
    return (
      <div className="max-w-3xl mx-auto px-4 sm:px-6 py-16">
        <EmptyState icon={ShoppingCart} title="سلتك فارغة" sub="أضف منتجات أولًا قبل إتمام الطلب">
          <button onClick={() => setView("products", null)} className="px-6 py-3 rounded-full kz-btn-primary kz-focus">تصفح المنتجات</button>
        </EmptyState>
      </div>
    );
  }

  return (
    <div className="max-w-5xl mx-auto px-4 sm:px-6 py-10 kz-fade-in">
      <CheckoutSteps current={1} />
      <div className="grid lg:grid-cols-[1.25fr_1fr] gap-6 lg:gap-8 items-start">
        <form ref={formRef} noValidate onSubmit={(e) => { e.preventDefault(); submit(); }} className="kz-card p-5 sm:p-8">
          <h1 className="kz-display font-extrabold text-2xl mb-1.5">بيانات الطلب</h1>
          <p className="kz-soft text-sm mb-7">الدفع عند الاستلام. سنتواصل معك لتأكيد الطلب قبل الشحن.</p>
          <div className="flex flex-col gap-5">
            <Field label="الاسم الكامل" error={errors.name}>
              {(field) => <input {...field} name="name" autoComplete="name" maxLength={100} value={form.name} onChange={(e) => set("name", e.target.value)} className={INPUT} placeholder="مثال: أحمد محمد" />}
            </Field>
            <div className="grid sm:grid-cols-2 gap-5">
              <Field label="رقم الهاتف" error={errors.phone}>
                {(field) => <input {...field} name="phone" type="tel" autoComplete="tel-national" inputMode="tel" dir="ltr" value={form.phone} onChange={(e) => set("phone", e.target.value)} className={INPUT} placeholder="01012345678" />}
              </Field>
              <Field label="المحافظة" error={errors.governorate}>
                {(field) => (
                  <select {...field} name="governorate" value={form.governorate} onChange={(e) => set("governorate", e.target.value)} className={INPUT}>
                    <option value="">اختر المحافظة</option>
                    {GOVERNORATES.map((g) => <option key={g} value={g}>{g}</option>)}
                  </select>
                )}
              </Field>
            </div>
            <Field label="العنوان بالتفصيل" error={errors.address}>
              {(field) => <textarea {...field} name="address" autoComplete="street-address" maxLength={300} rows={3} value={form.address} onChange={(e) => set("address", e.target.value)} className={`${INPUT} resize-none`} placeholder="الحي، الشارع، رقم العمارة..." />}
            </Field>
            <Field label="ملاحظات (اختياري)">
              {(field) => <textarea {...field} name="notes" maxLength={500} rows={2} value={form.notes} onChange={(e) => set("notes", e.target.value)} className={`${INPUT} resize-none`} placeholder="أي تفاصيل إضافية..." />}
            </Field>
            <button type="submit" disabled={placing} className="mt-1 py-4 rounded-full kz-btn-primary kz-focus flex items-center justify-center gap-2">
              {placing && <Spinner />} {placing ? "جارٍ إرسال الطلب..." : "تأكيد الطلب"}
            </button>
          </div>
        </form>

        <aside className="kz-card p-5 sm:p-6 lg:sticky lg:top-24" aria-label="ملخص الطلب">
          <p className="kz-display font-bold text-lg mb-5">ملخص الطلب</p>
          <div className="flex flex-col gap-5 max-h-[22rem] overflow-y-auto kz-scrollbar pl-2">
            {cart.map((item) => <CartLine key={item.cartId} item={item} updateQty={updateQty} removeItem={removeItem} />)}
          </div>
          <div className="border-t kz-line mt-5 pt-5 flex items-center justify-between">
            <span className="kz-soft text-sm">الإجمالي</span>
            <span className="kz-display font-extrabold text-2xl">{formatPrice(total)}</span>
          </div>
        </aside>
      </div>
    </div>
  );
}

/* ---------------------------------------------------------------
   ORDER SUCCESS VIEW
--------------------------------------------------------------- */
/** The clipboard API only exists on https and localhost, so fall back to a temporary text field. */
async function copyText(text) {
  try {
    await navigator.clipboard.writeText(text);
    return true;
  } catch {
    const field = document.createElement("textarea");
    field.value = text;
    field.style.cssText = "position:fixed;opacity:0";
    document.body.append(field);
    field.select();
    const copied = document.execCommand("copy");
    field.remove();
    return copied;
  }
}

function OrderSuccess({ order, setView }) {
  const [copied, setCopied] = useState(false);
  if (!order) return null;
  const copy = async () => {
    if (!await copyText(order.id)) return;
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  };
  const waText = `مرحبًا كنوز، لدي طلب رقم ${order.id} باسم ${order.customer.name}. أريد تأكيد التفاصيل.`;
  return (
    <div className="max-w-xl mx-auto px-4 sm:px-6 py-10 kz-fade-in">
      <CheckoutSteps current={2} />
      <div className="kz-card p-6 sm:p-10 text-center">
        <div className="kz-pill kz-pop w-16 h-16 rounded-full flex items-center justify-center mx-auto mb-5" style={{ "--tone": "var(--green)" }}>
          <Check size={28} />
        </div>
        <h1 className="kz-display font-extrabold text-2xl sm:text-3xl mb-2">تم استلام طلبك بنجاح</h1>
        <p className="kz-soft text-sm leading-7 mb-7">
          سيتواصل معك فريق كنوز قريبًا لتأكيد الطلب. يمكنك أيضًا تأكيد طلبك مباشرة عبر واتساب.
        </p>
        <div className="kz-surface-2 rounded-2xl p-5 mb-5">
          <p className="kz-soft text-xs mb-1">رقم الطلب</p>
          <p className="kz-display font-extrabold text-3xl kz-gold-text mb-3" dir="ltr">{order.id}</p>
          <button type="button" onClick={copy} className="kz-chip px-4 py-2 rounded-full text-xs kz-focus inline-flex items-center gap-1.5">
            {copied ? <Check size={14} /> : <Copy size={14} />} <span aria-live="polite">{copied ? "تم النسخ" : "نسخ رقم الطلب"}</span>
          </button>
        </div>
        {/* As saved by the store, so any mistake is easy to spot. */}
        <dl className="text-sm text-right mb-8">
          {[
            ["الإجمالي", formatPrice(order.total)],
            ["الاسم", order.customer.name],
            ["الهاتف", <span key="phone" dir="ltr">{order.customer.phone}</span>],
            ["العنوان", `${order.customer.governorate} — ${order.customer.address}`],
          ].map(([label, value]) => (
            <div key={label} className="flex justify-between gap-6 py-3 border-b kz-line last:border-0">
              <dt className="kz-soft">{label}</dt><dd className="font-bold text-left break-words min-w-0">{value}</dd>
            </div>
          ))}
        </dl>
        <div className="flex flex-col sm:flex-row gap-3">
          <a href={whatsappLink(waText)} target="_blank" rel="noreferrer" className="flex-1 flex items-center justify-center gap-2 px-5 py-3.5 rounded-full kz-btn-whatsapp">
            <MessageCircle size={17} /> تأكيد عبر واتساب
          </a>
          <button onClick={() => setView("home")} className="flex-1 px-5 py-3.5 rounded-full kz-btn-outline kz-focus">
            العودة للرئيسية
          </button>
        </div>
      </div>
    </div>
  );
}

/* ---------------------------------------------------------------
   CONTACT VIEW
--------------------------------------------------------------- */
function ContactView() {
  const card = "kz-card kz-lift p-7 flex flex-col items-center gap-3";
  const icon = "w-12 h-12 rounded-2xl flex items-center justify-center kz-gold-text";
  const tint = { background: "var(--gold-tint)" };
  return (
    <div className="max-w-3xl mx-auto px-4 sm:px-6 py-16 kz-fade-in text-center">
      <h1 className="kz-display font-extrabold text-3xl sm:text-4xl mb-3">تواصل معنا</h1>
      <p className="kz-soft mb-10 max-w-md mx-auto leading-7">
        فريق كنوز جاهز للرد على استفساراتك ومساعدتك في اختيار كنوز بيتك.
      </p>
      <div className="grid sm:grid-cols-3 gap-4 sm:gap-5">
        <a href={`https://wa.me/${STORE_WHATSAPP}`} target="_blank" rel="noreferrer" className={card}>
          <span className={icon} style={tint}><MessageCircle size={22} /></span>
          <span className="kz-display font-bold text-sm">واتساب</span>
          <span className="text-xs kz-soft" dir="ltr">+20 100 123 4567</span>
        </a>
        <a href="tel:01001234567" className={card}>
          <span className={icon} style={tint}><Phone size={22} /></span>
          <span className="kz-display font-bold text-sm">اتصال مباشر</span>
          <span className="text-xs kz-soft" dir="ltr">01001234567</span>
        </a>
        <div className={card}>
          <span className={icon} style={tint}><MapPin size={22} /></span>
          <span className="kz-display font-bold text-sm">الموقع</span>
          <span className="text-xs kz-soft">الفيوم، مصر</span>
        </div>
      </div>
    </div>
  );
}

/* ---------------------------------------------------------------
   ADMIN: PRODUCT FORM MODAL
--------------------------------------------------------------- */
function ProductForm({ open, onClose, onSave, categories, initial, adminApi }) {
  const blank = { name: "", categoryId: categories[0]?.id || "", price: "", oldPrice: "", desc: "", images: [], featured: false, inStock: true, variantLabel: "", variantOptions: "" };
  const [form, setForm] = useState(blank);
  const fileRef = useRef(null);

  useEffect(() => {
    if (open) {
      if (initial) {
        setForm({
          name: initial.name, categoryId: initial.categoryId, price: initial.price, oldPrice: initial.oldPrice || "",
          desc: initial.desc, images: initial.images, featured: initial.featured, inStock: initial.inStock,
          variantLabel: initial.variants?.[0]?.label || "", variantOptions: initial.variants?.[0]?.options?.join("، ") || "",
        });
      } else {
        setForm(blank);
      }
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [open, initial]);

  const [uploading, setUploading] = useState(0);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const openings = useRef(0);

  useEffect(() => {
    openings.current += 1; // uploads started for an earlier product are no longer ours
    setUploading(0);
    setSaving(false);
    setError("");
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [open, initial]);

  const set = (k, v) => setForm((f) => ({ ...f, [k]: v }));

  const handleFiles = async (e) => {
    const files = Array.from(e.target.files || []);
    e.target.value = "";
    setError("");
    const opening = openings.current;

    // Checked here for a quick answer; the API checks again.
    const valid = files.filter((file) => {
      const problem = !IMAGE_TYPES.includes(file.type) ? "INVALID_IMAGE" : file.size > MAX_IMAGE_BYTES ? "PAYLOAD_TOO_LARGE" : null;
      if (problem) setError(`${file.name}: ${ERROR_MESSAGES[problem]}`);
      return !problem;
    });

    setUploading((n) => n + valid.length);
    for (const file of valid) {
      try {
        const data = new FormData();
        data.append("file", file);
        const { url } = await adminApi("/admin/uploads", { method: "POST", form: data, timeout: 60000 });
        if (openings.current !== opening) return;
        setForm((f) => ({ ...f, images: [...f.images, url] }));
      } catch (err) {
        if (openings.current !== opening) return;
        setError(`${file.name}: ${errorMessage(err)}`);
      }
      setUploading((n) => n - 1);
    }
  };

  const removeImage = (idx) => setForm((f) => ({ ...f, images: f.images.filter((_, i) => i !== idx) }));

  const submit = async () => {
    const price = Number(form.price);
    const oldPrice = form.oldPrice ? Number(form.oldPrice) : null;
    const label = form.variantLabel.trim();
    const options = [...new Set(form.variantOptions.split(/[،,]/).map((s) => s.trim()).filter(Boolean))];

    if (!form.name.trim()) return setError("اسم المنتج مطلوب.");
    if (!form.categoryId) return setError("اختر فئة للمنتج. إذا لم تكن هناك فئات، أضف فئة أولًا.");
    if (!(price > 0)) return setError("أدخل سعرًا أكبر من صفر.");
    if (oldPrice !== null && oldPrice <= price) return setError("السعر قبل الخصم يجب أن يكون أعلى من السعر الحالي. اتركه فارغًا إذا لم يكن هناك خصم.");
    if (!!label !== options.length > 0) return setError("أدخل اسم المتغيّر وخياراته معًا، أو اتركهما فارغين.");

    setError("");
    setSaving(true);
    const opening = openings.current;
    try {
      await onSave({
        id: initial?.id,
        name: form.name.trim(),
        categoryId: form.categoryId,
        price,
        oldPrice, // null clears an old discount
        desc: form.desc.trim(),
        images: form.images,
        featured: form.featured,
        inStock: form.inStock,
        variants: label ? [{ label, options }] : [],
      });
    } catch (err) {
      if (openings.current === opening) setError(errorMessage(err));
    } finally {
      if (openings.current === opening) setSaving(false);
    }
  };

  return (
    <Modal open={open} onClose={onClose} title={initial ? "تعديل منتج" : "إضافة منتج جديد"} wide>
      <div className="grid sm:grid-cols-2 gap-5">
        <Field label="اسم المنتج" className="sm:col-span-2">
          {(field) => <input {...field} maxLength={150} value={form.name} onChange={(e) => set("name", e.target.value)} className={INPUT} />}
        </Field>
        <Field label="الفئة">
          {(field) => (
            <select {...field} value={form.categoryId} onChange={(e) => set("categoryId", e.target.value)} className={INPUT}>
              {categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
            </select>
          )}
        </Field>
        <div className="grid grid-cols-2 gap-3">
          <Field label="السعر">
            {(field) => <input {...field} type="number" min="0" step="0.01" value={form.price} onChange={(e) => set("price", e.target.value)} className={INPUT} />}
          </Field>
          <Field label="السعر قبل الخصم">
            {(field) => <input {...field} type="number" min="0" step="0.01" value={form.oldPrice} onChange={(e) => set("oldPrice", e.target.value)} className={INPUT} placeholder="اختياري" />}
          </Field>
        </div>
        <Field label="الوصف" className="sm:col-span-2">
          {(field) => <textarea {...field} maxLength={2000} value={form.desc} onChange={(e) => set("desc", e.target.value)} rows={3} className={`${INPUT} resize-none`} />}
        </Field>
        <Field label="اسم المتغيّر (اختياري)">
          {(field) => <input {...field} maxLength={60} value={form.variantLabel} onChange={(e) => set("variantLabel", e.target.value)} placeholder="مثال: المقاس" className={INPUT} />}
        </Field>
        <Field label="خيارات المتغيّر (افصل بفاصلة)">
          {(field) => <input {...field} value={form.variantOptions} onChange={(e) => set("variantOptions", e.target.value)} placeholder="صغير، متوسط، كبير" className={INPUT} />}
        </Field>

        <div className="sm:col-span-2">
          <p className="text-sm font-bold kz-display mb-2">صور المنتج</p>
          <div className="flex flex-wrap items-center gap-3">
            {form.images.map((im, i) => (
              <div key={i} className="kz-media relative w-[88px] h-[88px] rounded-2xl overflow-hidden border kz-line">
                <img src={im} alt="" className="w-full h-full object-cover" />
                <button type="button" onClick={() => removeImage(i)} aria-label="حذف الصورة" className="absolute top-1 left-1 rounded-full p-1 kz-focus" style={{ background: "rgba(0,0,0,.7)", color: "#fff" }}><X size={13} /></button>
              </div>
            ))}
            <button type="button" onClick={() => fileRef.current?.click()} className="w-[88px] h-[88px] rounded-2xl border border-dashed flex flex-col items-center justify-center gap-1.5 kz-hover kz-focus kz-soft" style={{ borderColor: "var(--input-line)" }}>
              <Upload size={17} />
              <span className="text-[11px] font-medium">رفع صورة</span>
            </button>
            {uploading > 0 && (
              <span className="flex items-center gap-2 text-xs kz-soft"><Spinner /> جارٍ رفع الصور ({uploading.toLocaleString("ar-EG")})</span>
            )}
            <input ref={fileRef} type="file" accept={IMAGE_TYPES.join(",")} multiple hidden onChange={handleFiles} />
          </div>
          <p className="text-xs kz-soft mt-2">JPG أو PNG أو WebP، حتى 5 ميجابايت للصورة.</p>
        </div>

        {[["featured", "منتج مميز (يظهر في الرئيسية)"], ["inStock", "متوفر بالمخزون"]].map(([key, label]) => (
          <label key={key} className="kz-surface-2 flex items-center gap-3 text-sm font-medium px-4 py-3 rounded-xl">
            <input type="checkbox" checked={form[key]} onChange={(e) => set(key, e.target.checked)} className="w-4 h-4 kz-focus" style={{ accentColor: "var(--primary)" }} /> {label}
          </label>
        ))}
      </div>

      {error && <p role="alert" className="text-sm mt-5 kz-rust-text">{error}</p>}
      <div className="flex gap-3 mt-7">
        <button type="button" onClick={submit} disabled={saving || uploading > 0} className="flex-1 py-3.5 rounded-full kz-btn-primary kz-focus flex items-center justify-center gap-2">
          {saving && <Spinner />} حفظ المنتج
        </button>
        <button type="button" onClick={onClose} className="flex-1 py-3.5 rounded-full kz-btn-outline kz-focus">إلغاء</button>
      </div>
    </Modal>
  );
}

/* ---------------------------------------------------------------
   ADMIN DASHBOARD
--------------------------------------------------------------- */
function AdminOverview({ adminApi }) {
  const [state, setState] = useState({ loading: true });

  const load = () => {
    setState({ loading: true });
    Promise.all([adminApi("/admin/stats"), adminApi("/admin/orders?limit=5")])
      .then(([stats, latest]) => setState({ stats, latest: latest.data }))
      .catch((error) => setState({ error }));
  };
  useEffect(load, [adminApi]);

  if (state.loading) return <ListSkeleton />;
  if (state.error) return <LoadError message={errorMessage(state.error)} onRetry={load} />;

  const { stats, latest } = state;
  const cards = [
    { label: "إجمالي المبيعات", value: formatPrice(stats.revenue), hint: "بدون الطلبات الملغية", icon: Wallet, tone: "var(--gold-text)" },
    { label: "طلبات جديدة", value: stats.newOrderCount.toLocaleString("ar-EG"), hint: "في انتظار التأكيد", icon: Sparkles, tone: "var(--blue)" },
    { label: "إجمالي الطلبات", value: stats.orderCount.toLocaleString("ar-EG"), hint: "كل الحالات", icon: ClipboardList, tone: "var(--purple)" },
    { label: "إجمالي المنتجات", value: stats.productCount.toLocaleString("ar-EG"), hint: "معروضة في المتجر", icon: Package, tone: "var(--green)" },
  ];
  return (
    <div>
      <h2 className="kz-display font-extrabold text-2xl mb-6">نظرة عامة</h2>
      <div className="grid grid-cols-2 xl:grid-cols-4 gap-3 sm:gap-4 mb-6">
        {cards.map((c) => (
          <div key={c.label} className="kz-card p-4 sm:p-5">
            <div className="flex items-center justify-between gap-2 mb-4">
              <p className="text-xs sm:text-sm kz-soft font-medium">{c.label}</p>
              <span className="kz-pill w-9 h-9 rounded-xl flex items-center justify-center flex-shrink-0" style={{ "--tone": c.tone }}><c.icon size={16} /></span>
            </div>
            <p className="kz-display font-extrabold text-xl sm:text-2xl leading-tight mb-1">{c.value}</p>
            <p className="text-xs kz-soft">{c.hint}</p>
          </div>
        ))}
      </div>
      <div className="kz-card p-5 sm:p-6">
        <p className="kz-display font-bold mb-3">أحدث الطلبات</p>
        {latest.length === 0 ? (
          <p className="text-sm kz-soft py-4">لا توجد طلبات بعد</p>
        ) : latest.map((o) => (
          <div key={o.id} className="flex items-center justify-between gap-3 text-sm border-b kz-line py-3.5 last:border-0 last:pb-0">
            <span className="min-w-0 flex flex-wrap items-baseline gap-x-3"><span className="font-bold kz-display">{o.id}</span><span className="kz-soft truncate">{o.customer.name}</span></span>
            <span className="flex items-center gap-3"><span className="hidden sm:inline font-bold">{formatPrice(o.total)}</span><StatusPill status={o.status} /></span>
          </div>
        ))}
      </div>
    </div>
  );
}

function AdminProducts({ products, categories, adminApi, onSave, onDelete }) {
  const [formOpen, setFormOpen] = useState(false);
  const [editing, setEditing] = useState(null);
  const [confirmDelete, setConfirmDelete] = useState(null);
  const [query, setQuery] = useState("");
  const shown = products.filter((p) => p.name.toLowerCase().includes(query.trim().toLowerCase()));
  const iconButton = "p-2.5 rounded-xl kz-hover kz-focus";

  return (
    <div>
      <div className="flex flex-wrap items-center gap-3 mb-6">
        <h2 className="kz-display font-extrabold text-2xl ml-auto">المنتجات</h2>
        <div className="relative w-full sm:w-64 order-last sm:order-none">
          <Search size={16} className="absolute right-4 top-1/2 -translate-y-1/2 kz-soft pointer-events-none" />
          <input type="search" aria-label="ابحث باسم المنتج" placeholder="ابحث باسم المنتج" value={query} onChange={(e) => setQuery(e.target.value)} className="kz-input w-full rounded-full py-2.5 pr-10 pl-4 text-sm kz-focus" />
        </div>
        <button onClick={() => { setEditing(null); setFormOpen(true); }} className="flex items-center gap-1.5 px-5 py-2.5 rounded-full kz-btn-primary text-sm kz-focus">
          <PlusCircle size={16} /> إضافة منتج
        </button>
      </div>

      {shown.length === 0 ? (
        <div className="kz-card">
          {products.length === 0
            ? <EmptyState icon={Package} title="لا توجد منتجات بعد" sub="أضف فئة أولًا، ثم أضف أول منتج" />
            : <EmptyState icon={PackageSearch} title="لا توجد نتائج" sub="لا يوجد منتج بهذا الاسم" />}
        </div>
      ) : (
        <div className="kz-card overflow-x-auto kz-scrollbar">
          <table className="w-full text-sm min-w-[620px]">
            <thead>
              <tr className="kz-surface-2 text-right kz-soft text-xs">
                {["المنتج", "الفئة", "السعر", "الحالة", "إجراءات"].map((h) => <th key={h} className="px-5 py-3.5 font-bold">{h}</th>)}
              </tr>
            </thead>
            <tbody>
              {shown.map((p) => (
                <tr key={p.id} className="border-t kz-line kz-hover">
                  <td className="px-5 py-3.5">
                    <div className="flex items-center gap-3">
                      <img src={productImage(p)} alt="" className="kz-media w-12 h-12 rounded-xl object-cover" />
                      <span className="font-bold line-clamp-2 max-w-[220px]">{p.name}</span>
                    </div>
                  </td>
                  <td className="px-5 py-3.5 kz-soft">{categories.find((c) => c.id === p.categoryId)?.name}</td>
                  <td className="px-5 py-3.5">
                    <span className="font-bold whitespace-nowrap">{formatPrice(p.price)}</span>
                    {p.oldPrice && <s className="block text-xs kz-soft whitespace-nowrap">{formatPrice(p.oldPrice)}</s>}
                  </td>
                  <td className="px-5 py-3.5">
                    <div className="flex flex-wrap gap-1.5">
                      <span className="kz-pill px-2.5 py-1 rounded-full text-xs font-bold kz-display whitespace-nowrap" style={{ "--tone": p.inStock ? "var(--green)" : "var(--rust-text)" }}>{p.inStock ? "متوفر" : "غير متوفر"}</span>
                      {p.featured && <span className="kz-pill px-2.5 py-1 rounded-full text-xs font-bold kz-display" style={{ "--tone": "var(--gold-text)" }}>مميز</span>}
                    </div>
                  </td>
                  <td className="px-5 py-3.5">
                    <div className="flex gap-1">
                      <button onClick={() => { setEditing(p); setFormOpen(true); }} className={iconButton} aria-label={`تعديل ${p.name}`}><Pencil size={15} /></button>
                      <button onClick={() => setConfirmDelete(p)} className={`${iconButton} kz-rust-text`} aria-label={`حذف ${p.name}`}><Trash2 size={15} /></button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <ProductForm
        open={formOpen}
        onClose={() => setFormOpen(false)}
        categories={categories}
        initial={editing}
        adminApi={adminApi}
        onSave={async (data) => { await onSave(data); setFormOpen(false); }}
      />

      <Modal open={!!confirmDelete} onClose={() => setConfirmDelete(null)} title="تأكيد الحذف">
        <p className="text-sm kz-soft leading-7 mb-6">هل أنت متأكد من حذف &quot;{confirmDelete?.name}&quot;؟ لا يمكن التراجع عن هذا الإجراء.</p>
        <div className="flex gap-3">
          <button onClick={() => { onDelete(confirmDelete.id); setConfirmDelete(null); }} className="flex-1 py-3 rounded-full kz-btn-danger text-sm kz-focus">حذف</button>
          <button onClick={() => setConfirmDelete(null)} className="flex-1 py-3 rounded-full kz-btn-outline text-sm kz-focus">إلغاء</button>
        </div>
      </Modal>
    </div>
  );
}

function AdminCategories({ categories, products, onAdd, onRename, onDelete }) {
  const [newName, setNewName] = useState("");
  const [renaming, setRenaming] = useState(null);
  const [renameValue, setRenameValue] = useState("");
  const iconButton = "p-2.5 rounded-xl kz-hover kz-focus";

  const add = async (e) => {
    e.preventDefault();
    if (newName.trim() && await onAdd(newName.trim())) setNewName("");
  };
  const rename = (e) => {
    e.preventDefault();
    if (renameValue.trim()) onRename(renaming, renameValue.trim());
    setRenaming(null);
  };

  return (
    <div>
      <h2 className="kz-display font-extrabold text-2xl mb-6">الفئات</h2>
      <form onSubmit={add} className="kz-card p-5 mb-5">
        <label htmlFor="new-category" className="text-sm font-bold kz-display block mb-2">إضافة فئة جديدة</label>
        <div className="flex gap-2">
          <input id="new-category" value={newName} maxLength={60} onChange={(e) => setNewName(e.target.value)} placeholder="اسم الفئة" className={`${INPUT} flex-1 min-w-0`} />
          <button type="submit" className="px-6 rounded-xl kz-btn-primary text-sm kz-focus">إضافة</button>
        </div>
      </form>
      {categories.length === 0 && <div className="kz-card"><EmptyState icon={LayoutGrid} title="لا توجد فئات بعد" sub="أضف أول فئة لتتمكن من إضافة المنتجات" /></div>}
      <div className="grid xl:grid-cols-2 gap-3">
        {categories.map((c) => {
          const Icon = ICONS[c.icon] || Gem;
          const count = products.filter((p) => p.categoryId === c.id).length;
          return (
            <div key={c.id} className="kz-card p-4 flex items-center gap-3">
              <span className="kz-tile !rounded-xl w-11 h-11 flex items-center justify-center flex-shrink-0" style={{ background: c.color }}><Icon size={18} /></span>
              {renaming === c.id ? (
                <form onSubmit={rename} className="flex-1 min-w-0 flex items-center gap-1">
                  <input autoFocus aria-label="الاسم الجديد" maxLength={60} value={renameValue} onChange={(e) => setRenameValue(e.target.value)} className="kz-input flex-1 min-w-0 rounded-lg px-3 py-2 text-sm kz-focus" />
                  <button type="submit" className={iconButton} aria-label="حفظ الاسم"><Check size={16} /></button>
                </form>
              ) : (
                <>
                  <span className="flex-1 min-w-0"><span className="block font-bold text-sm truncate">{c.name}</span><span className="text-xs kz-soft">{productCountLabel(count)}</span></span>
                  <button onClick={() => { setRenaming(c.id); setRenameValue(c.name); }} className={iconButton} aria-label={`تعديل ${c.name}`}><Pencil size={15} /></button>
                </>
              )}
              <button onClick={() => onDelete(c.id)} className={`${iconButton} kz-rust-text`} aria-label={`حذف ${c.name}`}><Trash2 size={15} /></button>
            </div>
          );
        })}
      </div>
    </div>
  );
}

function AdminOrders({ adminApi, notifyError }) {
  const [status, setStatus] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [page, setPage] = useState(1);
  const [reloads, setReloads] = useState(0);
  const [expanded, setExpanded] = useState(null);
  const [saving, setSaving] = useState(null);
  const [state, setState] = useState({ loading: true });

  const rangeInvalid = !!from && !!to && from > to;

  useEffect(() => {
    if (rangeInvalid) return;
    let current = true; // ignore an answer that arrives after the filters have changed again
    const query = new URLSearchParams({ page, limit: 20 });
    if (status) query.set("status", status);
    if (from) query.set("from", cairoFrom(from));
    if (to) query.set("to", cairoTo(to));

    setState({ loading: true });
    adminApi(`/admin/orders?${query}`)
      .then((result) => current && setState({ orders: result.data, total: result.total, pages: Math.ceil(result.total / result.pageSize) }))
      .catch((error) => current && setState({ error }));
    return () => { current = false; };
  }, [adminApi, status, from, to, page, reloads, rangeInvalid]);

  const filterBy = (setter) => (value) => { setter(value); setPage(1); setExpanded(null); };
  const chooseStatus = filterBy(setStatus);
  const chooseFrom = filterBy(setFrom);
  const chooseTo = filterBy(setTo);

  const changeStatus = async (order, next) => {
    setSaving(order.id);
    try {
      const updated = await adminApi(`/admin/orders/${order.id}/status`, { method: "PATCH", json: { status: next } });
      setState((s) => ({ ...s, orders: s.orders?.map((o) => (o.id === updated.id ? updated : o)) }));
    } catch (error) {
      notifyError(error);
      if (error.status === 409 || error.status === 404) setReloads((n) => n + 1);
    } finally {
      setSaving(null);
    }
  };

  return (
    <div>
      <h2 className="kz-display font-extrabold text-2xl mb-6">الطلبات</h2>
      <div className="flex gap-2 mb-4 overflow-x-auto kz-no-scrollbar -mx-4 px-4 py-1 sm:mx-0 sm:px-0 sm:flex-wrap">
        <button onClick={() => chooseStatus("")} aria-pressed={status === ""} className={`kz-chip px-4 py-2 rounded-full text-sm whitespace-nowrap kz-focus ${status === "" ? "active" : ""}`}>الكل</button>
        {ORDER_STATUSES.map((s) => (
          <button key={s.key} onClick={() => chooseStatus(s.key)} aria-pressed={status === s.key} className={`kz-chip px-4 py-2 rounded-full text-sm whitespace-nowrap kz-focus ${status === s.key ? "active" : ""}`}>{s.label}</button>
        ))}
      </div>
      <div className="flex flex-wrap items-center gap-3 mb-5 text-sm">
        <label className="flex items-center gap-2">من
          <input type="date" value={from} max={to || undefined} onChange={(e) => chooseFrom(e.target.value)} className="kz-input rounded-lg px-3 py-1.5 kz-focus" />
        </label>
        <label className="flex items-center gap-2">إلى
          <input type="date" value={to} min={from || undefined} onChange={(e) => chooseTo(e.target.value)} className="kz-input rounded-lg px-3 py-1.5 kz-focus" />
        </label>
        {(from || to) && (
          <button onClick={() => { chooseFrom(""); chooseTo(""); }} className="text-xs font-bold kz-primary-text kz-focus rounded">مسح التاريخ</button>
        )}
        <span className="text-xs kz-soft">بتوقيت القاهرة</span>
      </div>

      {rangeInvalid ? (
        <p className="text-sm kz-rust-text">تاريخ البداية يجب أن يسبق تاريخ النهاية.</p>
      ) : state.loading ? (
        <ListSkeleton />
      ) : state.error ? (
        <LoadError message={errorMessage(state.error)} onRetry={() => setReloads((n) => n + 1)} />
      ) : state.orders.length === 0 ? (
        <EmptyState icon={ClipboardList} title="لا توجد طلبات" sub={status || from || to ? "لا توجد طلبات تطابق هذا البحث" : "ستظهر الطلبات الجديدة هنا"} />
      ) : (
        <>
          <div className="flex flex-col gap-3">
            {state.orders.map((o) => {
              const next = ORDER_STATUSES.find((s) => s.key === o.status)?.next || [];
              return (
                <div key={o.id} className="kz-card overflow-hidden">
                  <button onClick={() => setExpanded(expanded === o.id ? null : o.id)} aria-expanded={expanded === o.id} className="w-full flex flex-wrap items-center gap-3 justify-between px-5 py-4 text-right kz-hover kz-focus">
                    <div className="flex flex-wrap items-center gap-3">
                      <span className="font-bold kz-display">{o.id}</span>
                      <span className="text-sm kz-soft">{o.customer.name}</span>
                      <span className="text-xs kz-soft">{formatDateTime(o.createdAt)}</span>
                    </div>
                    <div className="flex items-center gap-3">
                      <span className="text-sm font-bold">{formatPrice(o.total)}</span>
                      <StatusPill status={o.status} />
                      <ChevronDown size={16} className={`transition-transform ${expanded === o.id ? "rotate-180" : ""}`} />
                    </div>
                  </button>
                  {expanded === o.id && (
                    <div className="kz-surface-2 kz-fade-in border-t kz-line p-5 grid sm:grid-cols-2 gap-6">
                      <div>
                        <p className="text-xs font-bold kz-gold-text mb-2">بيانات العميل</p>
                        <p className="text-sm font-bold">{o.customer.name}</p>
                        <p className="text-sm"><a href={`tel:${o.customer.phone}`} dir="ltr" className="kz-primary-text font-medium rounded">{o.customer.phone}</a></p>
                        <p className="text-sm kz-soft">{o.customer.governorate} — {o.customer.address}</p>
                        {o.customer.notes && <p className="text-xs kz-soft mt-1">ملاحظات: {o.customer.notes}</p>}
                        {next.length > 0 && (
                          <div className="mt-3">
                            <label htmlFor={`status-${o.id}`} className="text-xs font-bold kz-display block mb-1">تغيير الحالة</label>
                            <select id={`status-${o.id}`} value="" disabled={saving === o.id} onChange={(e) => changeStatus(o, e.target.value)} className="kz-input rounded-lg px-3 py-2.5 text-sm kz-focus">
                              <option value="" disabled>{saving === o.id ? "جارٍ الحفظ..." : "اختر الحالة التالية"}</option>
                              {ORDER_STATUSES.filter((s) => next.includes(s.key)).map((s) => <option key={s.key} value={s.key}>{s.label}</option>)}
                            </select>
                          </div>
                        )}
                      </div>
                      <div>
                        <p className="text-xs font-bold kz-gold-text mb-2">المنتجات</p>
                        <div className="flex flex-col gap-2">
                          {o.items.map((it, i) => (
                            <div key={i} className="flex items-center justify-between gap-3 text-sm">
                              <span>{it.name} {it.variantChoice ? `(${it.variantChoice})` : ""} × {it.qty}</span>
                              <span className="font-bold whitespace-nowrap">{formatPrice(it.price * it.qty)}</span>
                            </div>
                          ))}
                        </div>
                      </div>
                    </div>
                  )}
                </div>
              );
            })}
          </div>
          {state.pages > 1 && (
            <div className="flex items-center justify-center gap-4 mt-6 text-sm">
              <button disabled={page <= 1} onClick={() => setPage(page - 1)} className="px-4 py-2 rounded-full kz-btn-outline kz-focus disabled:opacity-40">السابق</button>
              <span className="kz-soft">صفحة {page.toLocaleString("ar-EG")} من {state.pages.toLocaleString("ar-EG")}</span>
              <button disabled={page >= state.pages} onClick={() => setPage(page + 1)} className="px-4 py-2 rounded-full kz-btn-outline kz-focus disabled:opacity-40">التالي</button>
            </div>
          )}
        </>
      )}
    </div>
  );
}

function AdminDashboard({ products, categories, adminApi, notifyError, onExit, onSignOut, onSaveProduct, onDeleteProduct, onAddCategory, onRenameCategory, onDeleteCategory }) {
  const [tab, setTab] = useState("overview");
  const tabs = [
    { key: "overview", label: "نظرة عامة", icon: TrendingUp },
    { key: "products", label: "المنتجات", icon: Package },
    { key: "categories", label: "الفئات", icon: LayoutGrid },
    { key: "orders", label: "الطلبات", icon: ClipboardList },
  ];
  const secondary = "kz-hover kz-focus flex items-center gap-2 px-4 py-2.5 rounded-xl text-sm font-bold whitespace-nowrap";
  return (
    <div className="min-h-screen kz-bg lg:flex">
      <aside className="kz-header backdrop-blur-md sticky top-0 z-30 lg:h-screen lg:w-64 flex-shrink-0 lg:border-b-0 lg:border-l kz-line flex flex-col">
        <div className="flex items-center justify-between px-4 lg:px-6 h-16 lg:h-24">
          <Logo size={40} />
          <div className="flex items-center lg:hidden">
            <ThemeToggle />
            <button onClick={onExit} className="p-2.5 rounded-full kz-hover kz-focus" aria-label="الذهاب للمتجر"><ShoppingBag size={19} /></button>
            <button onClick={onSignOut} className="p-2.5 rounded-full kz-hover kz-focus kz-rust-text" aria-label="تسجيل الخروج"><LogOut size={19} /></button>
          </div>
        </div>
        <nav className="flex lg:flex-col gap-1 overflow-x-auto kz-no-scrollbar px-3 lg:px-4 pb-3 lg:pb-0" aria-label="لوحة التحكم">
          {tabs.map((t) => (
            <button key={t.key} onClick={() => setTab(t.key)} aria-current={tab === t.key ? "page" : undefined} className={`flex items-center gap-2.5 px-4 py-2.5 lg:py-3 rounded-xl text-sm font-bold whitespace-nowrap kz-focus ${tab === t.key ? "kz-primary-bg" : "kz-hover kz-soft"}`}>
              <t.icon size={17} /> {t.label}
            </button>
          ))}
        </nav>
        <div className="hidden lg:flex flex-col gap-1 mt-auto p-4 border-t kz-line">
          <ThemeToggle labelled />
          <button onClick={onExit} className={secondary}><ShoppingBag size={16} /> الذهاب للمتجر</button>
          <button onClick={onSignOut} className={`${secondary} kz-rust-text`}><LogOut size={16} /> تسجيل الخروج</button>
        </div>
      </aside>
      <main key={tab} className="flex-1 min-w-0 kz-fade-in px-4 sm:px-8 py-6 lg:py-9 max-w-6xl">
        {tab === "overview" && <AdminOverview adminApi={adminApi} />}
        {tab === "products" && <AdminProducts products={products} categories={categories} adminApi={adminApi} onSave={onSaveProduct} onDelete={onDeleteProduct} />}
        {tab === "categories" && <AdminCategories categories={categories} products={products} onAdd={onAddCategory} onRename={onRenameCategory} onDelete={onDeleteCategory} />}
        {tab === "orders" && <AdminOrders adminApi={adminApi} notifyError={notifyError} />}
      </main>
    </div>
  );
}

function AdminLoginPage({ notice, onSuccess, onBackToStore }) {
  const [username, setUsername] = useState("");
  const [pass, setPass] = useState("");
  const [err, setErr] = useState("");
  const [busy, setBusy] = useState(false);

  const submit = async (e) => {
    e.preventDefault();
    if (busy) return;
    if (!username.trim() || !pass) return setErr("أدخل اسم المستخدم وكلمة المرور.");
    setBusy(true);
    setErr("");
    try {
      onSuccess(await api("/admin/login", { method: "POST", json: { username: username.trim(), password: pass } }));
    } catch (error) {
      setErr(errorMessage(error));
      setBusy(false);
    }
  };

  return (
    <div className="min-h-screen kz-hero flex items-center justify-center px-4 py-10">
      <div className="absolute top-4 left-4"><ThemeToggle /></div>
      <div className="w-full max-w-sm kz-fade-in">
        <div className="flex justify-center mb-6">
          <Logo showWordmark={false} size={72} />
        </div>
        <div className="kz-card p-7 sm:p-8" style={{ boxShadow: "var(--shadow-lg)" }}>
          <div className="text-center mb-7">
            <h1 className="kz-display font-extrabold text-xl flex items-center justify-center gap-2"><Lock size={17} className="kz-gold-text" /> دخول لوحة التحكم</h1>
            <p className="text-xs kz-soft mt-2">هذه المنطقة مخصصة لصاحب المتجر فقط</p>
          </div>

          {notice && !err && (
            <p role="status" className="text-sm rounded-xl px-4 py-3 mb-5 leading-6" style={{ background: "var(--gold-tint)" }}>{notice}</p>
          )}

          <form onSubmit={submit} className="flex flex-col gap-4">
            <div>
              <label htmlFor="admin-username" className="text-sm font-bold kz-display block mb-1.5">اسم المستخدم</label>
              <input id="admin-username" autoFocus autoComplete="username" dir="ltr" value={username} onChange={(e) => { setUsername(e.target.value); setErr(""); }} className={INPUT} />
            </div>
            <div>
              <label htmlFor="admin-password" className="text-sm font-bold kz-display block mb-1.5">كلمة المرور</label>
              <input id="admin-password" type="password" autoComplete="current-password" dir="ltr" value={pass} onChange={(e) => { setPass(e.target.value); setErr(""); }} className={INPUT} />
            </div>
            {err && <p role="alert" className="text-xs kz-rust-text">{err}</p>}
            <button type="submit" disabled={busy} className="w-full mt-2 py-3.5 rounded-full kz-btn-primary kz-focus flex items-center justify-center gap-2">
              {busy && <Spinner />} دخول
            </button>
          </form>
        </div>
        <button onClick={onBackToStore} className="w-full text-center text-sm kz-soft kz-link mt-6 kz-focus rounded">
          العودة للمتجر
        </button>
      </div>
    </div>
  );
}

/* ---------------------------------------------------------------
   APP ROOT
--------------------------------------------------------------- */
function Root({ themeContext, children }) {
  return (
    <ThemeContext.Provider value={themeContext}>
      <div className="kz-root" data-theme={themeContext.theme}>
        <style>{THEME}</style>
        {children}
      </div>
    </ThemeContext.Provider>
  );
}

export default function KunuzApp() {
  const [categories, setCategories] = useState([]);
  const [products, setProducts] = useState([]);
  const [catalog, setCatalog] = useState({ loading: true, error: null });
  const [cart, setCart] = useState(loadCart);
  const [placing, setPlacing] = useState(false);

  const [session, setSession] = useState(loadSession);
  const [loginNotice, setLoginNotice] = useState("");
  const adminAuthed = !!session;

  const [view, setViewRaw] = useState(() =>
    (typeof window !== "undefined" && window.location.hash === "#admin") ? "admin-login" : "home"
  );
  const [categoryFilter, setCategoryFilter] = useState(null);
  const [selectedProductId, setSelectedProductId] = useState(null);
  const [lastOrder, setLastOrder] = useState(null);

  const [cartOpen, setCartOpen] = useState(false);
  const [mobileOpen, setMobileOpen] = useState(false);
  const [toasts, setToasts] = useState([]);
  const [focusSearch, setFocusSearch] = useState(false);
  const onSearchFocused = useCallback(() => setFocusSearch(false), []);
  const themeContext = useTheme();

  function setView_(v, catId) {
    if (catId !== undefined) setCategoryFilter(catId);
    setViewRaw(v);
    setMobileOpen(false);
    if (v === "admin-login" || v === "admin") {
      if (window.location.hash !== "#admin") window.location.hash = "admin";
    } else if (window.location.hash === "#admin") {
      window.history.replaceState(null, "", window.location.pathname + window.location.search);
    }
    window.scrollTo({ top: 0, behavior: "auto" });
  }

  // Lets a bookmarked/typed "#admin" hash open the gate at any point, not just on first load
  useEffect(() => {
    const onHashChange = () => {
      if (window.location.hash === "#admin") setViewRaw(adminAuthed ? "admin" : "admin-login");
    };
    window.addEventListener("hashchange", onHashChange);
    return () => window.removeEventListener("hashchange", onHashChange);
  }, [adminAuthed]);

  // Safety net: never render the dashboard without a successful login
  useEffect(() => {
    if (view === "admin" && !adminAuthed) setView_("admin-login");
    if (view === "admin-login" && adminAuthed) setView_("admin");
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [view, adminAuthed]);


  const pushToast = useCallback((message, tone = "success") => {
    const id = Date.now() + Math.random();
    setToasts((t) => [...t, { id, message, tone }]);
    setTimeout(() => setToasts((t) => t.filter((x) => x.id !== id)), tone === "error" ? 6000 : 2600);
  }, []);

  /* ---- Catalogue ---- */
  // `quiet` refreshes behind the current page instead of replacing it with a spinner.
  const loadCatalog = useCallback(async ({ quiet = false } = {}) => {
    if (!quiet) setCatalog({ loading: true, error: null });
    try {
      const [nextCategories, nextProducts] = await Promise.all([api("/categories"), fetchAllProducts()]);
      setCategories(nextCategories);
      setProducts(nextProducts);
      setCatalog({ loading: false, error: null });
    } catch (error) {
      if (!quiet) setCatalog({ loading: false, error });
    }
  }, []);
  useEffect(() => { loadCatalog(); }, [loadCatalog]);

  // The API charges current prices, so refresh them before the customer confirms.
  useEffect(() => { if (view === "checkout") loadCatalog({ quiet: true }); }, [view, loadCatalog]);

  /* ---- Admin session ---- */
  const signOut = useCallback((notice = "") => {
    storeSession(null);
    setSession(null);
    setLoginNotice(notice);
  }, []);

  const signIn = (newSession) => {
    storeSession(newSession);
    setSession(newSession);
    setLoginNotice("");
    setView_("admin");
  };

  // Every /admin/* call goes through here. A 401 returns to the login gate with an explanation.
  const token = session?.token;
  const adminApi = useCallback(async (path, options) => {
    try {
      return await api(path, { ...options, token });
    } catch (error) {
      if (error.status === 401) signOut(ERROR_MESSAGES.UNAUTHORIZED);
      throw error;
    }
  }, [token, signOut]);

  const notifyError = useCallback((error) => {
    if (error.status !== 401) pushToast(errorMessage(error), "error"); // a 401 is explained on the login page
  }, [pushToast]);

  /* ---- Cart ---- */
  const openProduct = (id) => { setSelectedProductId(id); setView_("product"); };

  // One key per checkout: a double-click or a retry repeats the same order instead of placing a second one.
  // It is stored with the cart, so refreshing after a lost reply still retries the same order.
  const checkoutKey = useRef(readStored(CHECKOUT_KEY));
  const placingRef = useRef(false);

  const setCheckoutKey = (key) => {
    checkoutKey.current = key;
    writeStored(CHECKOUT_KEY, key);
  };

  useEffect(() => { writeStored(CART_KEY, cart.length > 0 ? JSON.stringify(cart) : null); }, [cart]);

  // Another tab changed the cart or placed the order; show the same thing here.
  useEffect(() => {
    const onStorage = (e) => {
      if (placingRef.current) return;
      if (e.key === CART_KEY) setCart(loadCart());
      if (e.key === CHECKOUT_KEY) checkoutKey.current = e.newValue;
    };
    window.addEventListener("storage", onStorage);
    return () => window.removeEventListener("storage", onStorage);
  }, []);

  const changeCart = (update) => {
    if (placingRef.current) return; // the order being sent must match what is on screen
    setCheckoutKey(null);           // a different cart is a different order
    setCart(update);
  };

  const addToCart = (product, qty, variantChoice) => {
    const variantLabel = product.variants?.[0]?.label || null;
    changeCart((c) => {
      const existing = c.find((it) => it.productId === product.id && it.variantChoice === variantChoice);
      if (existing) {
        return c.map((it) => it.cartId === existing.cartId ? { ...it, qty: Math.min(99, it.qty + qty) } : it);
      }
      return [...c, {
        cartId: `${product.id}-${variantChoice || "base"}-${Date.now()}`,
        productId: product.id, name: product.name, price: product.price,
        image: productImage(product), qty, variantChoice: variantChoice || null, variantLabel,
      }];
    });
    pushToast("تمت إضافة المنتج للسلة");
  };

  const orderNow = (product, qty, variantChoice) => {
    addToCart(product, qty, variantChoice);
    setView_("checkout");
  };

  const quickOrderFromCard = (product) => {
    // A size or colour has to be chosen first.
    if (product.variants.length > 0) return openProduct(product.id);
    addToCart(product, 1, null);
    setCartOpen(true);
  };

  const updateCartQty = (cartId, qty) => changeCart((c) => c.map((it) => it.cartId === cartId ? { ...it, qty } : it));
  const removeCartItem = (cartId) => changeCart((c) => c.filter((it) => it.cartId !== cartId));

  // Show today's name and price even if the item was added before they changed.
  const pricedCart = useMemo(() => cart.map((it) => {
    const product = products.find((p) => p.id === it.productId);
    return product
      ? { ...it, name: product.name, price: product.price, image: productImage(product), unavailable: !product.inStock }
      : { ...it, unavailable: !catalog.loading && !catalog.error };
  }), [cart, products, catalog]);
  const cartTotal = pricedCart.reduce((s, it) => s + it.price * it.qty, 0);
  const cartCount = cart.reduce((s, it) => s + it.qty, 0);

  const placeOrder = async (customer) => {
    if (placingRef.current) return;
    placingRef.current = true;
    setPlacing(true);
    if (!checkoutKey.current) setCheckoutKey(newIdempotencyKey());
    try {
      const order = await api("/orders", {
        method: "POST",
        headers: { "Idempotency-Key": checkoutKey.current },
        json: {
          customer: {
            name: customer.name.trim(), phone: customer.phone.trim(), governorate: customer.governorate,
            address: customer.address.trim(), notes: customer.notes.trim() || null,
          },
          items: cart.map(({ productId, qty, variantChoice }) => ({ productId, qty, variantChoice })),
        },
      });
      setCheckoutKey(null);
      setCart([]);
      setLastOrder(order);
      setView_("order-success");
    } catch (error) {
      // An earlier attempt did get through, with other details. The next press is a deliberate new order.
      if (error.code === "IDEMPOTENCY_KEY_REUSED") setCheckoutKey(null);
      if (["PRODUCT_NOT_FOUND", "OUT_OF_STOCK", "INVALID_VARIANT"].includes(error.code)) loadCatalog({ quiet: true });
      notifyError(error);
    } finally {
      placingRef.current = false;
      setPlacing(false);
    }
  };

  /* ---- Admin catalogue ---- */
  // Throws on failure so the form can stay open and show the reason.
  const saveProduct = async ({ id, ...data }) => {
    const saved = id
      ? await adminApi(`/admin/products/${id}`, { method: "PATCH", json: data })
      : await adminApi("/admin/products", { method: "POST", json: data });
    setProducts((ps) => id ? ps.map((p) => p.id === id ? saved : p) : [saved, ...ps]);
    pushToast(id ? "تم تحديث المنتج" : "تمت إضافة المنتج");
  };

  const attempt = async (action, successMessage) => {
    try {
      await action();
      pushToast(successMessage);
      return true;
    } catch (error) {
      notifyError(error);
      if (error.status === 404 || error.status === 409) loadCatalog({ quiet: true });
      return false;
    }
  };

  const deleteProduct = (id) => attempt(async () => {
    await adminApi(`/admin/products/${id}`, { method: "DELETE" });
    setProducts((ps) => ps.filter((p) => p.id !== id));
  }, "تم حذف المنتج");

  const addCategory = (name) => attempt(async () => {
    const palette = ["#1E4640", "#B8863B", "#6D4AAE", "#A6472E", "#2563AE", "#12312C"];
    const created = await adminApi("/admin/categories", {
      method: "POST", json: { name, icon: "Gem", color: palette[categories.length % palette.length] },
    });
    setCategories((cs) => [...cs, created]);
  }, "تمت إضافة الفئة");

  const renameCategory = (id, name) => attempt(async () => {
    const updated = await adminApi(`/admin/categories/${id}`, { method: "PATCH", json: { name } });
    setCategories((cs) => cs.map((c) => c.id === id ? updated : c));
  }, "تم تحديث الفئة");

  const deleteCategory = (id) => attempt(async () => {
    await adminApi(`/admin/categories/${id}`, { method: "DELETE" });
    setCategories((cs) => cs.filter((c) => c.id !== id));
  }, "تم حذف الفئة");

  const selectedProduct = products.find((p) => p.id === selectedProductId);
  const catalogView = ["home", "products", "product"].includes(view);
  const { loading } = catalog;
  const catalogOk = !catalog.error;

  if (view === "admin-login") {
    return (
      <Root themeContext={themeContext}>
        <AdminLoginPage
          notice={loginNotice}
          onSuccess={signIn}
          onBackToStore={() => { setLoginNotice(""); setView_("home"); }}
        />
        <Toasts toasts={toasts} />
      </Root>
    );
  }

  if (view === "admin" && adminAuthed) {
    return (
      <Root themeContext={themeContext}>
        <AdminDashboard
          products={products} categories={categories}
          adminApi={adminApi} notifyError={notifyError}
          onExit={() => setView_("home")} onSignOut={() => signOut()}
          onSaveProduct={saveProduct} onDeleteProduct={deleteProduct}
          onAddCategory={addCategory} onRenameCategory={renameCategory} onDeleteCategory={deleteCategory}
        />
        <Toasts toasts={toasts} />
      </Root>
    );
  }

  return (
    <Root themeContext={themeContext}>
      <Header
        view={view} setView={setView_} cartCount={cartCount} onOpenCart={() => setCartOpen(true)}
        onSearch={() => { setFocusSearch(true); setView_("products"); }}
        mobileOpen={mobileOpen} setMobileOpen={setMobileOpen}
      />

      <main className="min-h-[60vh]">
        {catalogView && catalog.error && <LoadError message={errorMessage(catalog.error)} onRetry={() => loadCatalog()} />}
        {view === "home" && catalogOk && (
          <Home loading={loading} categories={categories} products={products} setView={setView_} onOpenProduct={openProduct} onQuickOrder={quickOrderFromCard} />
        )}
        {view === "products" && catalogOk && (
          <ProductsView
            loading={loading} categories={categories} products={products} initialCategory={categoryFilter}
            focusSearch={focusSearch} onSearchFocused={onSearchFocused}
            onOpenProduct={openProduct} onQuickOrder={quickOrderFromCard}
          />
        )}
        {view === "product" && catalogOk && loading && <ProductDetailSkeleton />}
        {view === "product" && catalogOk && !loading && !selectedProduct && (
          <EmptyState icon={Package} title="هذا المنتج لم يعد متاحًا" sub="تصفّح باقي المنتجات من صفحة المنتجات" />
        )}
        {view === "product" && catalogOk && !loading && selectedProduct && (
          <ProductDetail
            product={selectedProduct} products={products} categories={categories} setView={setView_}
            onAddToCart={addToCart} onOrderNow={orderNow} onOpenProduct={openProduct} onQuickOrder={quickOrderFromCard}
          />
        )}
        {view === "checkout" && (
          <CheckoutView placing={placing} cart={pricedCart} total={cartTotal} updateQty={updateCartQty} removeItem={removeCartItem} setView={setView_} placeOrder={placeOrder} />
        )}
        {view === "order-success" && <OrderSuccess order={lastOrder} setView={setView_} />}
        {view === "contact" && <ContactView />}
      </main>

      <Footer categories={categories} setView={setView_} />

      <CartDrawer
        open={cartOpen} onClose={() => setCartOpen(false)} cart={pricedCart}
        updateQty={updateCartQty} removeItem={removeCartItem} total={cartTotal}
        goCheckout={() => { setCartOpen(false); setView_("checkout"); }}
      />

      <a
        href={whatsappLink(WHATSAPP_GREETING)} target="_blank" rel="noreferrer"
        className="fixed bottom-6 left-4 sm:left-6 z-30 w-14 h-14 rounded-full flex items-center justify-center kz-btn-whatsapp"
        style={{ boxShadow: "var(--shadow-lg)" }}
        aria-label="تواصل عبر واتساب"
      >
        <MessageCircle size={24} />
      </a>

      <Toasts toasts={toasts} />
    </Root>
  );
}

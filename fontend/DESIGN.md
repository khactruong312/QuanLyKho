---
name: Industrial Logistics Precision
colors:
  surface: '#f8f9ff'
  surface-dim: '#ccdbf3'
  surface-bright: '#f8f9ff'
  surface-container-lowest: '#ffffff'
  surface-container-low: '#eff4ff'
  surface-container: '#e6eeff'
  surface-container-high: '#dce9ff'
  surface-container-highest: '#d5e3fc'
  on-surface: '#0d1c2e'
  on-surface-variant: '#444651'
  inverse-surface: '#233144'
  inverse-on-surface: '#eaf1ff'
  outline: '#757682'
  outline-variant: '#c5c5d3'
  surface-tint: '#4059aa'
  primary: '#00236f'
  on-primary: '#ffffff'
  primary-container: '#1e3a8a'
  on-primary-container: '#90a8ff'
  inverse-primary: '#b6c4ff'
  secondary: '#0051d5'
  on-secondary: '#ffffff'
  secondary-container: '#316bf3'
  on-secondary-container: '#fefcff'
  tertiary: '#442100'
  on-tertiary: '#ffffff'
  tertiary-container: '#653400'
  on-tertiary-container: '#fc922b'
  error: '#ba1a1a'
  on-error: '#ffffff'
  error-container: '#ffdad6'
  on-error-container: '#93000a'
  primary-fixed: '#dce1ff'
  primary-fixed-dim: '#b6c4ff'
  on-primary-fixed: '#00164e'
  on-primary-fixed-variant: '#264191'
  secondary-fixed: '#dbe1ff'
  secondary-fixed-dim: '#b4c5ff'
  on-secondary-fixed: '#00174b'
  on-secondary-fixed-variant: '#003ea8'
  tertiary-fixed: '#ffdcc3'
  tertiary-fixed-dim: '#ffb77d'
  on-tertiary-fixed: '#2f1500'
  on-tertiary-fixed-variant: '#6e3900'
  background: '#f8f9ff'
  on-background: '#0d1c2e'
  surface-variant: '#d5e3fc'
typography:
  display-lg:
    fontFamily: Inter
    fontSize: 32px
    fontWeight: '700'
    lineHeight: 40px
    letterSpacing: -0.02em
  display-lg-mobile:
    fontFamily: Inter
    fontSize: 24px
    fontWeight: '700'
    lineHeight: 32px
    letterSpacing: -0.01em
  headline-lg:
    fontFamily: Inter
    fontSize: 24px
    fontWeight: '600'
    lineHeight: 32px
    letterSpacing: -0.01em
  headline-md:
    fontFamily: Inter
    fontSize: 20px
    fontWeight: '600'
    lineHeight: 28px
  headline-sm:
    fontFamily: Inter
    fontSize: 16px
    fontWeight: '600'
    lineHeight: 24px
  body-lg:
    fontFamily: Inter
    fontSize: 15px
    fontWeight: '400'
    lineHeight: 22px
  body-md:
    fontFamily: Inter
    fontSize: 13px
    fontWeight: '400'
    lineHeight: 18px
  body-sm:
    fontFamily: Inter
    fontSize: 12px
    fontWeight: '400'
    lineHeight: 16px
  label-lg:
    fontFamily: Inter
    fontSize: 12px
    fontWeight: '600'
    lineHeight: 16px
    letterSpacing: 0.02em
  label-md:
    fontFamily: Inter
    fontSize: 11px
    fontWeight: '500'
    lineHeight: 14px
    letterSpacing: 0.01em
  code-md:
    fontFamily: JetBrains Mono
    fontSize: 12px
    fontWeight: '500'
    lineHeight: 16px
  code-sm:
    fontFamily: JetBrains Mono
    fontSize: 11px
    fontWeight: '400'
    lineHeight: 14px
rounded:
  sm: 0.125rem
  DEFAULT: 0.25rem
  md: 0.375rem
  lg: 0.5rem
  xl: 0.75rem
  full: 9999px
spacing:
  gutter: 1rem
  gutter-dense: 0.5rem
  margin: 1.5rem
  margin-mobile: 0.75rem
  space-xs: 0.25rem
  space-sm: 0.5rem
  space-md: 0.75rem
  space-lg: 1rem
  space-xl: 1.5rem
---

## Brand & Style

This design system is engineered for industrial-grade operational efficiency, warehouse logistics, and manufacturing oversight. Tailored for plant managers, inventory controllers, and logistics personnel operating in high-tempo industrial zones, the interface prioritizes immediate clarity, extreme data density, and zero-latency decision making.

The visual direction combines **Modern Corporate Precision** with utilitarian industrial discipline. It rejects superficial ornament in favor of structured data grids, sharp hierarchical contrast, and distinct functional color cues. The aesthetic evokes operational certitude, spatial control, and architectural solidity—built to endure continuous floor management on rugged tablets, desktop command consoles, and handheld logistics scanners.

## Colors

The palette establishes an authoritative, functional environment that differentiates system states instantly while minimizing eye strain across 10-hour monitoring shifts:

- **Primary (`#1E3A8A`)**: Deep Industrial Blue anchors global navigation, master system controls, table header states, and structural hierarchy.
- **Secondary (`#2563EB`)**: Electric Blue powers actionable elements, active data tab selections, primary triggers, and focused input indicators.
- **Tertiary (`#D97706`)**: Safety Amber signals threshold warnings, pending approvals, and minimum stock alerts.
- **Functional Semantics**:
  - **Success / Inbound (`#059669`)**: Confirmed batch movements, completed stock transfers, and cleared QA states.
  - **Critical / Out of Stock (`#DC2626`)**: Zero inventory, hardware faults, shipment halts, and hazardous discrepancy alerts.
- **Neutral & Structural Foundations**:
  - Canvas surface uses crisp slate (`#F8FAFC`), card modules sit on pure white (`#FFFFFF`), with interior structural division governed by hairline borders (`#E2E8F0`).
  - Text maintains high accessibility: Primary content (`#0F172A`), metadata/captions (`#475569`), and technical references/SKUs (`#64748B`).

## Typography

Typography focuses on high information density, optical clarity, and robust support for diacritics in Vietnamese alongside numerical alignment in financial and stock accounting:

- **Primary Interface Font (`Inter`)**: Deployed for body text, interactive controls, and UI headers. Standardized with tight tracking for clean display inside compact table cells. Numerical tracking is set with tabular figures (`font-variant-numeric: tabular-nums`) by default across all data-bound elements.
- **Technical & SKU Monospace (`JetBrains Mono`)**: Applied to all SKU identifiers, warehouse lot codes, bin locations, purchase order serials, and barcode numeric human-readable equivalents. This completely avoids ambiguous character misreads (such as `0` vs `O` or `1` vs `l`) during warehouse staging.

## Layout & Spacing

The layout follows a fluid-responsive enterprise grid with high-density data modes:

- **Desktop Framework (1280px+)**: A collapsed or persistent 240px operational sidebar navigates facilities and modules, accompanied by an adaptive 12-column grid. Inner margins default to `1.5rem`, using `1rem` gutters for standard cards and `0.5rem` gutters for dense data widgets.
- **Tablet / Rugged Terminal (768px - 1024px)**: The navigation folds into an icon-first rail (64px). Metrics reflow from 4 columns to 2x2 formations. Data tables switch to horizontal scrollable zones with fixed freeze-panes on SKU and action columns.
- **Mobile Handheld / Scanner (under 768px)**: Canvas margins drop to `0.75rem`. Complex tabular reports transform into stacked linear cards displaying key telemetry (SKU, current bin, quantity remaining, action button).
- **Rhythm**: Compact element pacing (`0.25rem` to `0.75rem`) ensures maximum vertical visibility on terminal screens, limiting excessive page scrolling during active pick-pack operations.

## Elevation & Depth

To maximize scanning speed and avoid visual fatigue under harsh warehouse or office lighting, this design system uses **Low-Contrast Outlines and Structural Surfaces** rather than deep, heavy drop shadows:

- **Base Layer (Level 0)**: Canvas background (`#F8FAFC`).
- **Surface Layer (Level 1)**: White data tiles, cards, and grid modules (`#FFFFFF`) delineated by a crisp `1px solid #E2E8F0` border.
- **Interactive Hover & Dropdown (Level 2)**: Flyouts, filter dropdowns, and date range pickers incorporate a subtle structural shadow: `0 4px 6px -1px rgba(15, 23, 42, 0.08), 0 2px 4px -2px rgba(15, 23, 42, 0.04)` combined with the standard border.
- **Modal Dialog & Scan Drawer (Level 3)**: Center modals and side-drawers for physical barcode/lot confirmation cast a firm overlay backdrop blur (`backdrop-filter: blur(2px)`) with a focused boundary shadow: `0 20px 25px -5px rgba(15, 23, 42, 0.15), 0 8px 10px -6px rgba(15, 23, 42, 0.1)`.

## Shapes

The shape system adopts a **Soft (Level 1)** geometric standard (`0.25rem` / `4px` base border-radius). This delivers a modern, disciplined aesthetic suited to high-density industrial dashboards:

- Buttons, form controls, and table rows use subtle 4px corner radii to maintain tight horizontal alignment.
- Metric containers and high-level card wrappers implement `rounded-lg` (`0.5rem` / `8px`).
- Badges and status pills use a controlled `rounded-full` exclusively when conveying operational state tags (e.g., Inbound, Low Stock, Cleared) to immediately separate metadata tags from actionable square buttons.

## Components

### Buttons
- **Primary**: Deep Industrial Blue (`#1E3A8A`) background, white text, bold typography. Active state elevates with Electric Blue (`#2563EB`). Height: 32px (compact data action) or 40px (toolbar action).
- **Secondary**: Crisp white background, `#E2E8F0` border, `#0F172A` text, hover shifts to `#F1F5F9`.
- **Destructive**: Subdued white surface with `#DC2626` border and text; active states invert to full red fill.

### Data Tables (High-Density)
- Headers: `#F8FAFC` background, `#475569` text, uppercase `label-md` tracking, explicit right alignment for numerical quantities.
- Rows: 36px standard row height, 1px border separator (`#E2E8F0`). Zebra striping is omitted in favor of clear hover states (`#F1F5F9`).
- Numbers & Values: Rendered in monospace/tabular numerals with zero vertical offset.

### Status Badges & Chips
- Formed with `0.25rem` padding inside, `rounded-full` shape.
- Color pair structure: 
  - **Inbound/Complete**: Light emerald tint background (`#ECFDF5`) with dark green text (`#065F46`).
  - **Low Stock/Alert**: Light crimson tint (`#FEF2F2`) with dark red text (`#991B1B`).
  - **Min Stock Warning**: Light amber tint (`#FFFBEB`) with dark amber text (`#92400E`).

### Inventory Level Indicators
- Horizontal stacked mini-meters (4px height) set within table cells. Bar fills proportionally using functional colors: green above buffer, amber at reorder point, red below minimum safety stock.

### KPI Metric Cards
- White background, 1px border. Displays metric title (`label-md`), massive numerical readout (`headline-md`), and immediate baseline change delta badge (e.g., `+12.4% vs last week`) colored strictly by operational outcome.

### Barcode & QR Code Visual Blocks
- Framed in a high-contrast white bounding box with a 1px border. Monospaced human-readable identifiers (`JetBrains Mono`) are placed directly below the symbology for dual verification by handheld scanners or visual operator audit.

### Input Fields & Filter Toolbars
- Compact 32px height, `#FFFFFF` surface, 1px border (`#CBD5E1`). Focus state: Electric Blue ring (`box-shadow: 0 0 0 2px rgba(37, 99, 235, 0.2)`). Quick filter tabs sit flush as a segment control with a crisp active slate indicator.
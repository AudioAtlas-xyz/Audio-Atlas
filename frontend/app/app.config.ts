export default defineAppConfig({
  ui: {
    // Nuxt UI 4 reads these from ui.colors (the old ui.primary / ui.gray keys
    // were ignored, so its components rendered in the library's green).
    // Both scales are defined in full, 50 to 950, in app/assets/css/main.css.
    colors: {
      primary: 'aurora',
      neutral: 'space'
    },

    button: {
      slots: {
        base: 'font-body font-medium rounded-md'
      },
    },

    input: {
      slots: {
        base: 'font-body rounded-md',
      },
    },

    badge: {
      slots: {
        base: 'rounded-full'
      },
    },

    card: {
      slots: {
        root: 'rounded-md overflow-hidden bg-surface-2 ring-1 ring-border', 
      },
    },

    alert: {
      slots: {
        root: 'rounded-md',
      },
    },

    breadcrumb: {
      slots: {
        link: 'text-xs',
      },
    },
  },
})

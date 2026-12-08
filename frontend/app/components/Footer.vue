<template>
  <footer class="app-footer">
    <div class="footer-inner">
      <span class="footer-license">CC BY-NC-SA 4.0</span>
      <nav class="footer-links">
        <NuxtLink to="/about">About</NuxtLink>
        <NuxtLink to="/privacy-policy">Privacy Policy</NuxtLink>
        <a
          href="https://github.com/AudioAtlas-xyz/Audio-Atlas"
          target="_blank"
          rel="noopener"
        >GitHub</a>
      </nav>
    </div>
  </footer>
</template>

<style scoped>
.app-footer {
  position: fixed;
  bottom: 0;
  left: 0;
  right: 0;
  z-index: 10;
  height: 2.25rem;
  background: var(--color-surface);
  border-top: 1px solid color-mix(in srgb, var(--color-accent-soft) 8%, transparent);
}

.footer-inner {
  display: flex;
  align-items: center;
  justify-content: space-between;
  max-width: 90rem;
  height: 100%;
  margin: 0 auto;
  padding: 0 1.5rem;
}

/* Was #4a6070, which is 3.0:1 on the page background — below AA, and now more
   visible since the footer sits directly over the globe on the landing page.
   --color-meta is 4.6:1 against the same background. */
.footer-license {
  font-family: var(--font-mono);
  font-size: 0.65rem;
  color: var(--color-meta);
}

.footer-links {
  display: flex;
  align-items: center;
  gap: 1.25rem;
}

.footer-links a {
  font-size: 0.7rem;
  color: var(--color-meta);
  text-decoration: none;
  transition: color 0.15s ease;
}

.footer-links a:hover {
  color: var(--color-accent-soft);
}
</style>

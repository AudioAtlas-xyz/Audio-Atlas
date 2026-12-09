<script setup lang="ts">
useSeoMeta({
  title: 'About',
  description: 'Audio Atlas is a community-built, curator-reviewed map of the world\'s music genres, licensed under CC BY-NC-SA 4.0 to support cultural preservation.',
  ogTitle: 'About | Audio Atlas',
  ogDescription: 'Audio Atlas is a community-built, curator-reviewed map of the world\'s music genres, licensed under CC BY-NC-SA 4.0 to support cultural preservation.',
  ogType: 'website'
})
</script>

<template>
  <!-- Main page wrapper -->
  <main class="about-page">
    <div class="about-container">
      <!-- Page title -->
      <h1>About</h1>

      <!-- Intro section -->
      <section>
        <h2>Audio Atlas</h2>
        <p>
          Audio Atlas is an interactive, community-driven map of the world’s music.
          It connects genres across countries, cultures, and histories, and makes
          musical discovery visual, explorable, and collaborative.
        </p>
      </section>

      <!-- Why it exists -->
      <section>
        <h2>Why it exists</h2>
        <p>
          Much of the world’s music is poorly documented. Knowledge about a genre often
          lives with a few musicians, a handful of recordings or a single community, and
          it can fade when they do. What is written down is scattered across languages
          and sources, and the music that streaming services and charts favour tends to
          crowd out the rest.
        </p>
        <p>
          Audio Atlas gathers that knowledge in one open place: where a genre comes from,
          how it sounds, what it grew out of and what grew out of it, with its sources and
          an example to listen to. Every entry is reviewed by curators, including for how
          it represents the people whose music it is, and the text is free to reuse for
          non-commercial purposes.
        </p>
      </section>

      <!-- Origin -->
      <section>
        <h2>Where it came from</h2>
        <p>
          Audio Atlas is an independent, non-commercial project. In 2025, students at the
          IT University of Copenhagen volunteered their time to help build its first
          version, and we are grateful for their work. Today it is run by a small
          volunteer team, and it grows through contributions from people around the world
          who know and love their music.
        </p>
      </section>

      <!-- How it works -->
      <section>
        <h2>How it Works</h2>

        <!-- Discover -->
        <h3>Discover</h3>
        <p>
          Browse the interactive globe. Click a country to see its genres. Dive into any genre
          to learn about its history, sound, instruments, and connections to other genres.
        </p>

        <!-- Contribute -->
        <h3>Contribute</h3>
        <p>
          Create a free account with GitHub or Google.
          Read our
          <NuxtLink
            to="/contribution-guidelines"
            class="link-green"
          >
            Contribution Guidelines
          </NuxtLink>
          and
          <NuxtLink
            to="/privacy-policy"
            class="link-green"
          >
            Privacy Policy
          </NuxtLink>.
          Then submit genres using our structured form.
          Submissions are reviewed for quality and cultural sensitivity before going live.
        </p>

        <!-- Connect -->
        <h3>Connect</h3>
        <p>
          Follow genre-to-genre links to trace how music styles influence each other across borders.
          Explore predecessors, sub-genres, and related genres worldwide.
        </p>
      </section>

      <!-- Open source section -->
      <section>
        <h2>Open Source</h2>
        <p>
          Audio Atlas is fully open source. The code is licensed under MIT,
          and all content is licensed under
          <a
            href="https://creativecommons.org/licenses/by-nc-sa/4.0/"
            target="_blank"
            rel="noopener noreferrer"
            class="link-green"
          >CC BY-NC-SA 4.0</a>:
          you may share and adapt it for non-commercial purposes, with credit, under the same licence.
        </p>
        <p>
          We believe knowledge about the world’s music should be freely accessible.
        </p>

        <p>
          <a
            href="https://github.com/AudioAtlas-xyz/Audio-Atlas"
            target="_blank"
            rel="noopener noreferrer"
            class="link-green"
          >
            View on GitHub ↗
          </a>
        </p>
      </section>

      <!-- Contact section -->
      <section>
        <h2>Contact</h2>
        <p>
          Questions, feedback, or cultural sensitivity concerns:
        </p>

        <p>
          <a
            href="mailto:projectaudioatlas@gmail.com"
            class="link-green"
          >
            projectaudioatlas@gmail.com
          </a>
        </p>
      </section>
    </div>
  </main>
</template>

<style scoped>
/* Page background and layout */
.about-page {
  min-height: 100vh;
  background: var(--color-shell);
  color: var(--color-ink);
  padding: 2rem 1.5rem 4rem;
}

/* Centered content container */
.about-container {
  max-width: 900px;
  margin: 0 auto;
  padding: 2.5rem;

  background: var(--color-bg);
  border: 1px solid color-mix(in srgb, var(--color-starlight) 18%, transparent);
  border-radius: 24px;

  box-shadow: 0 10px 30px rgba(0, 0, 0, 0.45);
}

/* Main heading */
h1 {
  margin-top: 0;
  font-size: 2.5rem;
}

/* Section spacing */
section {
  margin-top: 2rem;
}

/* Section titles */
h2 {
  color: var(--color-aurora);
  margin-bottom: 0.75rem;
}

/* Subsection titles */
h3 {
  margin-top: 1.5rem;
  color: var(--color-ink);
}

/* Paragraph styling */
p {
  line-height: 1.7;
  color: var(--color-ink);
}

/* Remove default link styling */
a {
  text-decoration: none;
}

/* Consistent green link style */
.link-green {
  color: var(--color-aurora);
  font-weight: 500;
  cursor: pointer;
  transition: opacity 0.2s ease, text-decoration 0.2s ease;
}

.link-green:hover {
  opacity: 0.85;
  text-decoration: underline;
}
</style>

/**
 * The picture shown when a link to the site is shared (iMessage, WhatsApp,
 * Slack, X, LinkedIn…). It is a real render of the globe in the Quiet dark
 * theme, 1200 × 630.
 *
 * Messaging apps and social networks cache link previews, many of them by the
 * image's address. When the picture changes, bump `v` so they fetch the new
 * one instead of showing the old one for weeks.
 */
export const SOCIAL_IMAGE = {
  url: 'https://audioatlas.xyz/og-image.png?v=2',
  width: 1200,
  height: 630,
  type: 'image/png',
  alt: 'Audio Atlas: a living map of the world\'s music. A dark globe with countries shaded vermilion by how many genres are documented for them.'
} as const

/**
 * The icons Nuxt UI's own components draw (appConfig.ui.icons defaults):
 * a select's chevron, a checkbox's tick, an alert's close button, a loading
 * spinner. The icon module's scan reads only this app's files, so these are
 * listed for it to bundle (see `icon.clientBundle` in nuxt.config.ts).
 *
 * Written as collection:name, the form the client bundle expects.
 */
export const NUXT_UI_ICONS = [
  'arrow-down', 'arrow-left', 'arrow-right', 'arrow-up', 'arrow-up-right',
  'check', 'chevron-down', 'chevron-left', 'chevron-right', 'chevron-up',
  'chevrons-left', 'chevrons-right', 'circle-alert', 'circle-check', 'circle-x',
  'copy', 'copy-check', 'ellipsis', 'eye', 'eye-off', 'file', 'folder',
  'folder-open', 'grip-vertical', 'hash', 'info', 'lightbulb', 'loader-circle',
  'menu', 'minus', 'monitor', 'moon', 'panel-left-close', 'panel-left-open',
  'plus', 'rotate-ccw', 'search', 'square', 'sun', 'triangle-alert', 'upload', 'x'
].map(name => `lucide:${name}`)

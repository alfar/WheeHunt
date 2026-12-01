import { definePreview } from '@storybook/react-vite'
import addonA11y from '@storybook/addon-a11y'
import addonDocs from '@storybook/addon-docs'
import '../src/index.css'
import { I18nProvider, type Locale } from '../src/i18n/I18n'

export default definePreview({
  addons: [addonA11y(), addonDocs()],

  globalTypes: {
    locale: {
      description: 'Language',
      toolbar: { icon: 'globe', items: [{ value: 'da', title: 'Dansk' }, { value: 'en', title: 'English' }], dynamicTitle: true },
    },
  },
  initialGlobals: { locale: 'da' },

  decorators: [
    // Phone-width column, with the translations. The player is mobile-only, so stories are drawn at phone width.
    (Story, context) => (
      <I18nProvider locale={context.globals.locale as Locale}>
        <div className="mx-auto max-w-md bg-slate-50 p-4">
          <Story />
        </div>
      </I18nProvider>
    ),
  ],

  parameters: {
    layout: 'fullscreen',
    controls: {
      matchers: {
        color: /(background|color)$/i,
        date: /Date$/i,
      },
    },
  },
})

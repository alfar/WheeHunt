import { useMemo } from 'react'
import type { Preview } from '@storybook/react-vite'
import '../src/index.css'
import { ApiProvider } from '../src/api/ApiContext'
import { createMockApi, type MockApiOptions } from '../src/api/mockApi'
import { I18nProvider, type Locale } from '../src/i18n/I18n'

const preview: Preview = {
  globalTypes: {
    locale: {
      description: 'Language',
      toolbar: { icon: 'globe', items: [{ value: 'da', title: 'Dansk' }, { value: 'en', title: 'English' }], dynamicTitle: true },
    },
  },
  initialGlobals: { locale: 'da' },

  decorators: [
    // Every story gets the translations and a fresh in-memory server. A story can tune the server with
    // `parameters: { mockApi: { delay: 1000, failBlocks: true } }`.
    (Story, context) => {
      const options = (context.parameters.mockApi ?? {}) as MockApiOptions
      // eslint-disable-next-line react-hooks/exhaustive-deps
      const api = useMemo(() => createMockApi(options), [context.id])
      return (
        <I18nProvider locale={context.globals.locale as Locale}>
          <ApiProvider api={api}>
            <div className="min-h-40 bg-slate-50 p-4"><Story /></div>
          </ApiProvider>
        </I18nProvider>
      )
    },
  ],

  parameters: {
    layout: 'fullscreen',
    controls: {
      matchers: {
       color: /(background|color)$/i,
       date: /Date$/i,
      },
    },

    a11y: {
      test: 'todo'
    }
  },
};

export default preview;

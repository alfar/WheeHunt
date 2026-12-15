import { useId, type ButtonHTMLAttributes, type HTMLAttributes, type InputHTMLAttributes, type ReactNode, type SelectHTMLAttributes, type TextareaHTMLAttributes } from 'react'
import { ApiError } from '../api/ApiError'
import type { SaveStatus } from '../hooks/useAutosave'
import { useT } from '../i18n/I18n'
import { HelpIcon } from './HelpIcon'

type Variant = 'primary' | 'secondary' | 'danger' | 'ghost'

const variants: Record<Variant, string> = {
  primary: 'bg-teal-700 text-white hover:bg-teal-800 disabled:bg-teal-300',
  secondary: 'bg-white text-slate-800 ring-1 ring-slate-300 hover:bg-slate-50 disabled:text-slate-400',
  danger: 'bg-white text-red-700 ring-1 ring-red-300 hover:bg-red-50 disabled:text-red-300',
  ghost: 'text-slate-600 hover:bg-slate-100 disabled:text-slate-300',
}

export function Button({ variant = 'secondary', className = '', ...props }: ButtonHTMLAttributes<HTMLButtonElement> & { variant?: Variant }) {
  return (
    <button
      type="button"
      className={`inline-flex items-center justify-center gap-1 rounded-md px-3 py-1.5 text-sm font-medium transition-colors focus:outline-2 focus:outline-offset-2 focus:outline-teal-600 disabled:cursor-not-allowed ${variants[variant]} ${className}`}
      {...props}
    />
  )
}

export function Field({ label, children, hint }: { label: string; children: (id: string) => ReactNode; hint?: string }) {
  const id = useId()
  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={id} className="text-sm font-medium text-slate-700">{label}</label>
      {children(id)}
      {hint && <p className="text-xs text-slate-500">{hint}</p>}
    </div>
  )
}

const inputClass = 'w-full rounded-md border border-slate-300 bg-white px-3 py-1.5 text-sm text-slate-900 focus:border-teal-600 focus:outline-2 focus:outline-teal-600'

export function TextInput({ label, hint, ...props }: InputHTMLAttributes<HTMLInputElement> & { label: string; hint?: string }) {
  return <Field label={label} hint={hint}>{(id) => <input id={id} className={inputClass} {...props} />}</Field>
}

export function TextArea({ label, hint, className = '', ...props }: TextareaHTMLAttributes<HTMLTextAreaElement> & { label: string; hint?: string }) {
  return <Field label={label} hint={hint}>{(id) => <textarea id={id} rows={4} className={`${inputClass} ${className}`} {...props} />}</Field>
}

export function Select({ label, children, ...props }: SelectHTMLAttributes<HTMLSelectElement> & { label: string }) {
  return <Field label={label}>{(id) => <select id={id} className={inputClass} {...props}>{children}</select>}</Field>
}

export function Card({ children, className = '', ...props }: HTMLAttributes<HTMLElement>) {
  return <section className={`rounded-lg border border-slate-200 bg-white p-4 shadow-sm ${className}`} {...props}>{children}</section>
}

/** A section heading. `help` is the explanation of the section: it hides behind a "?" next to the title until asked for. */
export function SectionTitle({ children, action, help }: { children: ReactNode; action?: ReactNode; help?: ReactNode }) {
  return (
    <div className="mb-3 flex items-center justify-between gap-2">
      <div className="flex items-center gap-2">
        <h2 className="text-lg font-semibold text-slate-900">{children}</h2>
        {help && <HelpIcon topic={typeof children === 'string' ? children : undefined}>{help}</HelpIcon>}
      </div>
      {action}
    </div>
  )
}

/** A problem from the server. The message is already in the UI language; the path says where. */
export function ErrorBanner({ error, title, onRetry }: { error: ApiError; title?: string; onRetry?: () => void }) {
  const t = useT()
  return (
    <div role="alert" className="flex items-start justify-between gap-3 rounded-md border border-red-300 bg-red-50 p-3 text-sm text-red-900">
      <div>
        {title && <p className="font-semibold">{title}</p>}
        <p>{error.message}</p>
        {error.path && <p className="mt-1 font-mono text-xs">{t('common.error.path', { path: error.path })}</p>}
      </div>
      {onRetry && <Button onClick={onRetry}>{t('common.retry')}</Button>}
    </div>
  )
}

export function Loading() {
  const t = useT()
  return <p className="py-8 text-center text-slate-500">{t('common.loading')}</p>
}

const statusStyle: Record<SaveStatus, string> = {
  saved: 'text-teal-700',
  dirty: 'text-amber-700',
  saving: 'text-slate-500',
  error: 'text-red-700',
}

/** The autosave indicator and the explicit Save button, for people who like to click it every now and then. */
export function SaveBar({ status, onSave }: { status: SaveStatus; onSave: () => void }) {
  const t = useT()
  const label = { saved: t('common.saved'), dirty: t('common.unsaved'), saving: t('common.saving'), error: t('common.saveFailed') }[status]
  return (
    <div className="flex items-center gap-3">
      <span role="status" className={`text-sm ${statusStyle[status]}`}>{label}</span>
      <Button variant="primary" onClick={onSave} disabled={status === 'saved' || status === 'saving'}>{t('common.save')}</Button>
    </div>
  )
}

/** A button that asks once more before doing something that cannot be undone. */
export function ConfirmButton({ children, onConfirm, ...props }: ButtonHTMLAttributes<HTMLButtonElement> & { onConfirm: () => void }) {
  const t = useT()
  return (
    <Button
      variant="danger"
      onClick={() => { if (window.confirm(t('common.confirmDelete'))) onConfirm() }}
      {...props}
    >
      {children}
    </Button>
  )
}

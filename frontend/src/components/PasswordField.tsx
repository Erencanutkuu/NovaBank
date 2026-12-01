import { useState, type InputHTMLAttributes } from 'react'
import { Field } from './Field.tsx'
import { Icon } from './Icon.tsx'

interface Props extends Omit<InputHTMLAttributes<HTMLInputElement>, 'type'> {
  label: string
  error?: string
  hint?: string
}

// Şifre alanı: yazılanı göster/gizle düğmesiyle.
export function PasswordField(props: Props) {
  const [visible, setVisible] = useState(false)

  return (
    <Field
      {...props}
      type={visible ? 'text' : 'password'}
      spellCheck={false}
      action={
        <button
          type="button"
          className="field-action"
          aria-label={visible ? 'Şifreyi gizle' : 'Şifreyi göster'}
          aria-pressed={visible}
          onClick={() => setVisible((current) => !current)}
        >
          <Icon name={visible ? 'eyeOff' : 'eye'} />
        </button>
      }
    />
  )
}

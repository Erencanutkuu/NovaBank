const PATHS = {
  plus: 'M12 5v14M5 12h14',
  down: 'M12 4v13M6 11.500l6 6 6-6M5 21h14',
  up: 'M12 20V7M6 12.500l6-6 6 6M5 3h14',
  lock: 'M7 11V8a5 5 0 0 1 10 0v3M5.500 11h13v9.500h-13z',
  copy: 'M9 9h11v11H9zM15 9V4H4v11h5',
  close: 'M6 6l12 12M18 6L6 18',
  left: 'M15 5l-7 7 7 7',
  right: 'M9 5l7 7-7 7',
  warning: 'M12 3.500L22 20.500H2zM12 10v5M12 17.600v.300',
  check: 'M4.500 12.500l5 5 10-11',
  transfer: 'M4 8h15M15 4l4 4-4 4M20 16H5M9 12l-4 4 4 4',
  eye: 'M2 12s3.600-7 10-7 10 7 10 7-3.600 7-10 7S2 12 2 12zM12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z',
  eyeOff: 'M3 3l18 18M10.600 6.100A9.800 9.800 0 0 1 12 6c6.400 0 10 6 10 6a17 17 0 0 1-3.200 3.900M6.600 6.600C3.700 8.400 2 12 2 12s3.600 6 10 6c1.700 0 3.200-.4 4.500-1.100M9.900 9.900a3 3 0 0 0 4.200 4.200',
  logout: 'M15 4h4v16h-4M10 8l-4 4 4 4M6 12h10',
} as const

export function Icon({ name }: { name: keyof typeof PATHS }) {
  return (
    <svg className="icon" viewBox="0 0 24 24" aria-hidden="true">
      <path d={PATHS[name]} />
    </svg>
  )
}

export function Star() {
  return (
    <svg className="star" viewBox="0 0 24 24" aria-hidden="true">
      <path d="M12 1c.9 6.600 4.400 10.100 11 11-6.600.9-10.100 4.400-11 11-.9-6.600-4.400-10.100-11-11 6.600-.9 10.100-4.400 11-11z" />
    </svg>
  )
}

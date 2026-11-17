interface SwitchProps {
  checked: boolean;
  onChange: () => void;
  'aria-labelledby'?: string;
  'aria-label'?: string;
}

export function Switch({ checked, onChange, ...aria }: SwitchProps) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      onClick={onChange}
      {...aria}
      className={`relative h-6 w-11 flex-none cursor-pointer rounded-full transition-colors ${
        checked ? 'bg-[#1c6b4a]' : 'bg-line-2'
      }`}
    >
      <span
        className={`absolute left-0 top-0.5 h-5 w-5 rounded-full bg-white shadow-sm transition-transform ${
          checked ? 'translate-x-[22px]' : 'translate-x-0.5'
        }`}
      />
    </button>
  );
}

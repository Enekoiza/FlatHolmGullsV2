import { Outlet } from 'react-router-dom';

export function PublicLayout() {
  return (
    <main className="mx-auto max-w-[1320px] px-[22px] pb-12 pt-[26px]">
      <Outlet />
    </main>
  );
}

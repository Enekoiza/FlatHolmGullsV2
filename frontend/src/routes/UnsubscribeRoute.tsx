import { useParams } from 'react-router-dom';
import { PageMeta } from '../components/PageMeta';
import { UnsubscribePage } from '../pages/UnsubscribePage';

export function UnsubscribeRoute() {
  const { token } = useParams<{ token: string }>();

  return (
    <>
      <PageMeta
        title="Manage your notifications"
        description="Choose which colour-ringed gulls you get emailed about when a new sighting is reported."
        path="/unsubscribe"
        noindex
      />
      <UnsubscribePage token={token ?? ''} />
    </>
  );
}

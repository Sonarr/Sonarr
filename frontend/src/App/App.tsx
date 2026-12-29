import { QueryClientProvider } from '@tanstack/react-query';
import React from 'react';
import {
  createBrowserRouter,
  createRoutesFromElements,
  Outlet,
  Route,
  RouterProvider,
  useMatches,
} from 'react-router-dom';
import Page from 'Components/Page/Page';
import ApplyTheme from './ApplyTheme';
import { appRouteElements, SERIES_INDEPENDENT } from './AppRoutes';
import { queryClient } from './queryClient';

function PageLayout() {
  const canRenderWithoutSeries = useMatches().some(
    ({ handle }) => handle === SERIES_INDEPENDENT
  );

  return (
    <>
      <ApplyTheme />
      <Page canRenderWithoutSeries={canRenderWithoutSeries}>
        <Outlet />
      </Page>
    </>
  );
}

const router = createBrowserRouter(
  createRoutesFromElements(
    <Route element={<PageLayout />}>{appRouteElements()}</Route>
  ),
  { basename: window.Sonarr.urlBase || undefined }
);

function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>
  );
}

export default App;

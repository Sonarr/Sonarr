import {
  ArcElement,
  Chart,
  ChartEvent,
  ChartOptions,
  Legend,
  LegendElement,
  LegendItem,
  Tooltip,
  TooltipItem,
} from 'chart.js';
import React, { useMemo } from 'react';
import { Doughnut } from 'react-chartjs-2';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import useChartColors from 'Statistics/useChartColors';
import formatPercent from 'Utilities/Number/formatPercent';
import ChartContainer, { getChartAriaLabel } from './ChartContainer';
import createSlicePattern from './createSlicePattern';

Chart.register(ArcElement, Tooltip, Legend);

export interface DoughnutChartItem {
  label: string;
  value: number;
  color: string;
}

interface DoughnutChartProps {
  title: string;
  items: DoughnutChartItem[];
}

function showSliceTooltip(
  chart: Chart<'doughnut'>,
  index: number,
  event: ChartEvent
) {
  const activeElements = [{ datasetIndex: 0, index }];

  chart.setActiveElements(activeElements);
  chart.tooltip?.setActiveElements(activeElements, {
    x: event.x ?? 0,
    y: event.y ?? 0,
  });
}

function hideSliceTooltip(chart: Chart<'doughnut'>) {
  chart.setActiveElements([]);
  chart.tooltip?.setActiveElements([], { x: 0, y: 0 });
}

function DoughnutChart({ title, items }: DoughnutChartProps) {
  const colors = useChartColors();
  const { enableColorImpairedMode } = useUiSettingsValues();

  const data = useMemo(() => {
    return {
      labels: items.map((item) => item.label),
      datasets: [
        {
          data: items.map((item) => item.value),
          backgroundColor: items.map((item, index) =>
            enableColorImpairedMode
              ? createSlicePattern(
                  item.color,
                  colors.colorImpairedStripe,
                  index
                )
              : item.color
          ),
          borderWidth: 0,
        },
      ],
    };
  }, [colors, enableColorImpairedMode, items]);

  const options = useMemo<ChartOptions<'doughnut'>>(() => {
    return {
      responsive: true,
      maintainAspectRatio: false,
      cutout: '60%',
      plugins: {
        legend: {
          position: 'bottom',
          labels: {
            color: colors.text,
          },
          onHover: (
            event: ChartEvent,
            legendItem: LegendItem,
            legend: LegendElement<'doughnut'>
          ) => {
            if (legendItem.hidden) {
              return;
            }

            showSliceTooltip(legend.chart, legendItem.index ?? 0, event);
            legend.chart.update();
          },
          onClick: (
            event: ChartEvent,
            legendItem: LegendItem,
            legend: LegendElement<'doughnut'>
          ) => {
            const chart = legend.chart;
            const index = legendItem.index ?? 0;

            chart.toggleDataVisibility(index);

            if (chart.getDataVisibility(index)) {
              showSliceTooltip(chart, index, event);
            } else {
              hideSliceTooltip(chart);
            }

            chart.update();
          },
          onLeave: (
            _event: ChartEvent,
            _legendItem: LegendItem,
            legend: LegendElement<'doughnut'>
          ) => {
            hideSliceTooltip(legend.chart);
            legend.chart.update();
          },
        },
        tooltip: {
          filter: (item: TooltipItem<'doughnut'>) =>
            item.chart.getDataVisibility(item.dataIndex),
          callbacks: {
            label: (context: TooltipItem<'doughnut'>) => {
              const total = items.reduce(
                (acc, item, index) =>
                  context.chart.getDataVisibility(index)
                    ? acc + item.value
                    : acc,
                0
              );

              return ` ${context.parsed.toLocaleString()} (${formatPercent(
                context.parsed,
                total,
                1
              )})`;
            },
          },
        },
      },
    };
  }, [colors, items]);

  return (
    <ChartContainer title={title}>
      <Doughnut
        data={data}
        options={options}
        aria-label={getChartAriaLabel(title, items)}
      />
    </ChartContainer>
  );
}

export default DoughnutChart;

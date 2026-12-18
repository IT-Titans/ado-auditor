<script setup lang="ts">
import { usedIcons } from "~/constants/icons";
import { categoryLabels } from "~/constants/labels";

const props = defineProps<{
  category: Category;
  summary: SummaryCounts;
  totals: number;
}>();

const counts = computed(() => countsOf(props.summary));

const rings = computed(() =>
  props.totals === 0 ? [] : buildRings(counts.value, props.totals)
);

const stats: ComputedRef<Array<Stat>> = computed(() =>
  buildStats(props.category, props.summary, props.totals)
);

const display = computed(() => gaugeDisplay(counts.value, props.totals));
</script>

<template>
  <UCard>
    <template #header>
      <ULink
        :to="`${$route.path}?tab=${category}`"
        class="text-lg font-semibold flex gap-2 items-center"
        :exact-hash="true"
        :exact-query="true"
      >
        <UIcon mode="svg" :name="usedIcons[category].default" />
        {{ categoryLabels.get(category) + " Rules" }}
      </ULink>
    </template>
    <div class="flex flex-col md:flex-row items-center gap-4">
      <StatGauge :rings>
        <span :class="['text-xl font-semibold', display.class]">
          {{ display.text }}
        </span>
      </StatGauge>
      <StatList :stats></StatList>
    </div>
  </UCard>
</template>

<style scoped></style>

<script setup lang="ts">
import type { NuxtError } from "#app";

const props = defineProps({
  error: Object as () => NuxtError,
});

const content = computed(() => getErrorContent(props.error?.statusCode));
</script>

<template>
  <NuxtLayout>
    <UContainer class="flex justify-center flex-col items-center h-full">
      <div class="text-center">
        <UIcon
          v-if="content.icon"
          :name="content.icon"
          mode="svg"
          :class="['mx-auto mb-6', content.iconClass]"
        />
        <p class="text-3xl text-base font-semibold text-primary">
          {{ error?.statusCode }}
        </p>
        <h2
          class="mt-4 text-5xl font-semibold tracking-tight text-balance sm:text-7xl"
        >
          {{ content.title }}
        </h2>
        <p class="mt-6 text-lg font-medium text-pretty sm:text-xl/8">
          {{ content.message }}
        </p>
        <ul
          v-if="content.suggestions"
          class="mt-6 inline-block text-left space-y-2 list-disc pl-5"
        >
          <li v-for="suggestion in content.suggestions" :key="suggestion">
            {{ suggestion }}
          </li>
        </ul>
        <div class="mt-10 flex items-center justify-center gap-x-6">
          <ULink to="/">Go back home</ULink>
        </div>
      </div>
    </UContainer>
  </NuxtLayout>
</template>

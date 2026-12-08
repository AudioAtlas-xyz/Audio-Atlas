<script setup lang="ts">
import { ref, reactive, computed, useTemplateRef } from 'vue'
import { useAsyncData, useApi } from '#imports'
import type {Genre} from "~/types/genre";
import Stepper from '../components/submission/Stepper.vue';
import SubmissionHeader from "~/components/submission/SubmissionHeader.vue";
const step = ref(3);
const { api } = useApi()

const { data } = await useAsyncData<Genre[]>('submission-form3-genres', () => api('/genres/all'))

const state = reactive({
  genresEvolvedfrom: [],
  genresRiseTo: [],
  simiargenres: []
})

const genreNames = computed(() =>
  data.value?.map(c => ({
    label: c.name,
    value: c.name
  })) ?? []
)

const form = useTemplateRef('form' )
</script>

<template>
  <SubmissionHeader/>
  <Stepper :current-state="step" />
  <div :class="$style.genreconnectionsformcard">
    <UForm ref="form" :state="state" />
    <UContainer style="padding: 3rem;">
    <div :class="$style.connections">Connections</div>
    <h1>Link this genre to others and add your sources. All fields are optional. </h1>

     <UFormField label="EVOLVED FROM" field="name">
        <SubmissionSelectMenu
          v-model="state.genresEvolvedfrom"
          :itemList ="genreNames"
          class="w-full"/>
      </UFormField>
      <div :class="$style.extraText">Genres this one grew out of or was heavily influenced by.</div>

      <UFormField label="GAVE RISE TO" field="name">
        <SubmissionSelectMenu
          v-model="state.genresRiseTo"
          :itemList ="genreNames"
          class="w-full"/>
      </UFormField>
      <div :class="$style.extraText">Genres that branched off or emerged from this one.</div>

      <UFormField label="SIMILAR TO" field="name">
        <SubmissionSelectMenu
          v-model="state.simiargenres"
          :itemList ="genreNames"
          class="w-full"/>
      </UFormField>
      <div :class="$style.extraText">Genres with a similar sound, feel, or cultural context.</div>

      <UFormField label="SOURCES">
        <UInput placeholder="https://..." style="color: var(--color-meta)" class="w-full"/>
      </UFormField>
      <div :class="$style.extraText">Wikipedia, academic papers, news articles, documentaries - anything that supports your submission. </div>

      <div :class="$style.contributorprofilelink">
        <div :class="$style.addanothersourcelink">+ Add another source</div>
      </div>

    </UContainer>
  </div>
</template>

<style module>
.genreconnectionsformcard {
  width: 50%;
  height: 37.5rem;
  border-radius: 6px;
  background-color: var(--color-surface);
  border: 1px solid var(--color-border);
  box-sizing: border-box;
  overflow: hidden;
  text-align: left;
  font-size: 0.75rem;
  color: var(--color-meta);
  font-family: var(--font-sans);
  margin: 2rem auto 0 auto;
}
h1 {
  color: var(--color-meta);
}
.connections {
  width: 4.813rem;
  position: relative;
  font-size: 1.25rem;
  font-weight: 500;
  font-family: var(--font-sans);
  color: var(--color-ink);
  text-align: left;
  display: inline-block;
}

UFormField{
  width: 100%;
}
UInput{
  width: 100%;
}
.extraText {
width: 616px;
height: 16px;
position: relative;
font-size: 12px;
line-height: 16px;
font-family: var(--font-sans);
color: var(--color-meta);
text-align: left;
display: inline-block;
}

.contributorprofilelink {
position: relative;
width: 100%;
display: flex;
align-items: center;
justify-content: flex-start;
text-align: left;
font-size: 10.1px;
color: var(--color-aurora);
font-family: var(--font-mono);
}

.addanothersourcelink {
position: relative;
font-size: 10.1px;
letter-spacing: 0.61px;
line-height: 16.13px;
font-family: var(--font-mono);
color: var(--color-aurora);
text-align: left;
}
</style>
